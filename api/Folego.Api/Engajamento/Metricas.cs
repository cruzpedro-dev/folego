using Folego.Api.Comum;
using Folego.Api.Data;
using Folego.Api.Habitos;
using Folego.Api.Nutricao;
using Folego.Api.Perfis;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Engajamento;

/// <summary>O que aconteceu num dia (para dicas e resumo semanal).</summary>
public record MetricasDia(
    DateOnly Data,
    int AguaMl,
    decimal? SonoHoras,
    int? Passos,
    int ItensDiario,
    double Kcal,
    double ProteinaG,
    double FibraG,
    int Treinos,
    decimal VolumeKg);

public record Metas(int AguaMl, int? Kcal, int? ProteinaG, int DiasTreinoSemana);

public record CheckinNoPeriodo(DateOnly Data, decimal PesoKg);

/// <summary>Tudo o que as regras precisam saber de um período, já calculado.</summary>
public record Metricas(
    DateOnly De,
    DateOnly Ate,
    bool TemPerfil,
    Objetivo? Objetivo,
    RestricoesCardapio Restricoes,
    Metas Metas,
    IReadOnlyList<MetricasDia> Dias,
    IReadOnlyList<CheckinNoPeriodo> Checkins,
    DateOnly? UltimoTreino,
    bool TemPlanoTreino,
    bool CheckinPendente,
    int SequenciaAgua)
{
    public MetricasDia Dia(DateOnly d) => Dias.First(x => x.Data == d);
}

/// <summary>Junta os dados de vários módulos num período (horário de Brasília).</summary>
public class ServicoMetricas(FolegoDbContext db, ServicoPlano planos)
{
    public async Task<Metricas> ColetarAsync(string usuarioId, DateOnly de, DateOnly ate, DateOnly hoje, CancellationToken ct)
    {
        var perfil = await planos.PerfilAsync(usuarioId, ct);
        var plano = perfil is null ? null : planos.Calcular(perfil).Plano;
        var planoTreino = await db.PlanosTreino.AsNoTracking().FirstOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);

        var aguaMeta = plano?.AguaMl
            ?? (perfil is null ? RegrasHabitos.AguaPadraoMl : (int)(Math.Round((double)perfil.PesoKg * 35 / 50, MidpointRounding.AwayFromZero) * 50));
        var metas = new Metas(aguaMeta, plano?.MetaKcal, plano?.Macros.ProteinaG,
            planoTreino?.DiasPorSemana ?? perfil?.DiasAcademiaPorSemana ?? 0);

        // Hábitos: busca desde 60 dias antes para calcular a sequência de água.
        var habitos = await db.RegistrosDiarios.AsNoTracking()
            .Where(r => r.UsuarioId == usuarioId && r.Data >= hoje.AddDays(-Calendario.DiasEditaveis) && r.Data <= ate)
            .ToListAsync(ct);

        var alimentos = await db.RegistrosAlimentos.AsNoTracking()
            .Where(r => r.UsuarioId == usuarioId && r.Data >= de && r.Data <= ate)
            .Select(r => new { r.Data, r.AlimentoId, r.Gramas })
            .ToListAsync(ct);

        var deUtc = new DateTimeOffset(de.AddDays(-1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var ateUtc = new DateTimeOffset(ate.AddDays(2).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var sessoes = (await db.SessoesTreino.AsNoTracking()
                .Where(s => s.UsuarioId == usuarioId && s.FinalizadaEm != null && s.IniciadaEm >= deUtc && s.IniciadaEm < ateUtc)
                .Select(s => new { s.IniciadaEm, Volume = s.Series.Sum(x => x.CargaKg * x.Repeticoes) })
                .ToListAsync(ct))
            .Select(s => (Data: ParaData(s.IniciadaEm), s.Volume))
            .ToList();

        var ultimoTreino = await db.SessoesTreino.AsNoTracking()
            .Where(s => s.UsuarioId == usuarioId && s.FinalizadaEm != null)
            .OrderByDescending(s => s.IniciadaEm)
            .Select(s => (DateTimeOffset?)s.IniciadaEm)
            .FirstOrDefaultAsync(ct);

        var checkins = await db.Checkins.AsNoTracking()
            .Where(c => c.UsuarioId == usuarioId)
            .OrderBy(c => c.Data)
            .Select(c => new CheckinNoPeriodo(c.Data, c.PesoKg))
            .ToListAsync(ct);
        var ultimoCheckin = checkins.LastOrDefault();

        var dias = Enumerable.Range(0, ate.DayNumber - de.DayNumber + 1).Select(i =>
        {
            var d = de.AddDays(i);
            var h = habitos.FirstOrDefault(x => x.Data == d);
            var nutrientes = Nutrientes.Somar(alimentos.Where(a => a.Data == d)
                .Select(a => CatalogoAlimentos.Buscar(a.AlimentoId) is { } al ? Nutrientes.De(al, a.Gramas) : Nutrientes.Zero));
            var treinosDoDia = sessoes.Where(s => s.Data == d).ToList();
            return new MetricasDia(d, h?.AguaMl ?? 0, h?.SonoHoras, h?.Passos, alimentos.Count(a => a.Data == d),
                nutrientes.Kcal, nutrientes.ProteinaG, nutrientes.FibraG, treinosDoDia.Count, treinosDoDia.Sum(s => s.Volume));
        }).ToList();

        return new Metricas(
            de, ate,
            perfil is not null,
            perfil?.Objetivo,
            perfil is null ? RestricoesCardapio.Nenhuma
                : new RestricoesCardapio(perfil.Vegetariano, perfil.Vegano, perfil.SemLactose, perfil.SemGluten, perfil.Alergias),
            metas,
            dias,
            checkins.Where(c => c.Data >= de && c.Data <= ate).ToList(),
            ultimoTreino is { } u ? ParaData(u) : null,
            planoTreino is not null,
            perfil is not null && (ultimoCheckin is null || ultimoCheckin.Data.AddDays(7) <= hoje),
            RegrasHabitos.Sequencia(habitos.Where(r => r.AguaMl >= aguaMeta).Select(r => r.Data), hoje));
    }

    private static DateOnly ParaData(DateTimeOffset momento) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(momento, Calendario.FusoBrasil).DateTime);
}
