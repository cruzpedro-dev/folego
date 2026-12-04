using Folego.Api.Comum;
using Folego.Api.Data;
using Folego.Api.Habitos;
using Folego.Api.Perfis;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Engajamento;

public record ConquistaResposta(string Codigo, string Nome, string Descricao, bool Conquistada, DateTimeOffset? ConquistadaEm, bool Nova, int Atual, int Alvo);

public record Sequencias(int Agua, int Diario, int SemanasTreino, int Checkins);

public record MetaPeso(decimal Inicio, decimal Atual, decimal Meta, int Percentual);

public record ProgressoResposta(
    int Pontos,
    Nivel Nivel,
    Sequencias Sequencias,
    MetaPeso? MetaPeso,
    Estatisticas Estatisticas,
    IReadOnlyList<ConquistaResposta> Conquistas);

/// <summary>Calcula estatísticas, pontos, nível e conquistas (e guarda as conquistas novas).</summary>
public class ServicoProgresso(FolegoDbContext db, ServicoPlano planos, TimeProvider relogio)
{
    private static DateOnly ParaData(DateTimeOffset m) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(m, Calendario.FusoBrasil).DateTime);

    public async Task<Estatisticas> EstatisticasAsync(string usuarioId, CancellationToken ct)
    {
        var hoje = Calendario.Hoje(relogio);
        var perfil = await planos.PerfilAsync(usuarioId, ct);
        var plano = perfil is null ? null : planos.Calcular(perfil).Plano;
        var metaAgua = plano?.AguaMl
            ?? (perfil is null ? RegrasHabitos.AguaPadraoMl : (int)(Math.Round((double)perfil.PesoKg * 35 / 50, MidpointRounding.AwayFromZero) * 50));

        // Treinos: data, volume e a maior carga de cada exercício na sessão (para os recordes).
        var series = await db.SeriesRegistradas.AsNoTracking()
            .Where(s => s.SessaoTreino!.UsuarioId == usuarioId && s.SessaoTreino.FinalizadaEm != null)
            .Select(s => new { s.SessaoTreinoId, s.SessaoTreino!.IniciadaEm, s.ExercicioSlug, s.CargaKg, s.Repeticoes })
            .ToListAsync(ct);
        var sessoes = await db.SessoesTreino.AsNoTracking()
            .Where(s => s.UsuarioId == usuarioId && s.FinalizadaEm != null)
            .Select(s => new { s.Id, s.IniciadaEm })
            .ToListAsync(ct);

        var recordes = 0;
        var maiores = new Dictionary<string, decimal>();
        foreach (var sessao in series.GroupBy(s => (s.SessaoTreinoId, s.IniciadaEm)).OrderBy(g => g.Key.IniciadaEm))
        {
            foreach (var exercicio in sessao.Where(s => s.CargaKg > 0).GroupBy(s => s.ExercicioSlug))
            {
                var maior = exercicio.Max(s => s.CargaKg);
                if (maiores.TryGetValue(exercicio.Key, out var anterior) && maior > anterior)
                    recordes++;
                maiores[exercicio.Key] = Math.Max(maior, maiores.GetValueOrDefault(exercicio.Key));
            }
        }

        var metaTreinos = (await db.PlanosTreino.AsNoTracking().Where(p => p.UsuarioId == usuarioId).Select(p => (int?)p.DiasPorSemana).FirstOrDefaultAsync(ct))
            ?? perfil?.DiasAcademiaPorSemana ?? 0;
        var porSemana = sessoes
            .GroupBy(s => ResumoSemanal.InicioDaSemana(ParaData(s.IniciadaEm)))
            .ToDictionary(g => g.Key, g => g.Count());
        var (_, semanasMaior) = Gamificacao.SequenciaSemanas(porSemana, metaTreinos, ResumoSemanal.InicioDaSemana(hoje));

        var diasAgua = await db.RegistrosDiarios.AsNoTracking()
            .Where(r => r.UsuarioId == usuarioId && r.AguaMl >= metaAgua)
            .Select(r => r.Data)
            .ToListAsync(ct);

        var diasDiario = await db.RegistrosAlimentos.AsNoTracking()
            .Where(r => r.UsuarioId == usuarioId)
            .GroupBy(r => r.Data)
            .Where(g => g.Count() >= 2)
            .Select(g => g.Key)
            .ToListAsync(ct);

        var checkins = await db.Checkins.AsNoTracking()
            .Where(c => c.UsuarioId == usuarioId)
            .OrderBy(c => c.Data)
            .Select(c => new { c.Data, c.PesoKg })
            .ToListAsync(ct);

        var favoritas = await db.RefeicoesFavoritas.CountAsync(f => f.UsuarioId == usuarioId, ct);
        var temDupla = await db.Parcerias.AnyAsync(p => p.UsuarioAId == usuarioId || p.UsuarioBId == usuarioId, ct);

        return new Estatisticas(
            sessoes.Count,
            series.Sum(s => s.CargaKg * s.Repeticoes),
            recordes,
            checkins.Count,
            diasAgua.Count,
            diasDiario.Count,
            RegrasHabitos.Sequencia(diasAgua, hoje),
            Gamificacao.MaiorSequencia(diasAgua),
            RegrasHabitos.Sequencia(diasDiario, hoje),
            Gamificacao.MaiorSequencia(diasDiario),
            porSemana.Count(kv => metaTreinos > 0 && kv.Value >= metaTreinos),
            semanasMaior,
            Gamificacao.SequenciaCheckins(checkins.Select(c => c.Data).ToList(), hoje),
            favoritas,
            temDupla,
            BateuMetaPeso(perfil, checkins.FirstOrDefault()?.PesoKg));
    }

    private static bool BateuMetaPeso(Perfil? perfil, decimal? pesoInicial)
    {
        if (perfil?.PesoMetaKg is not { } meta || pesoInicial is not { } inicio || inicio == meta)
            return false;
        return inicio > meta ? perfil.PesoKg <= meta : perfil.PesoKg >= meta;
    }

    public async Task<ProgressoResposta> ProgressoAsync(string usuarioId, CancellationToken ct)
    {
        var e = await EstatisticasAsync(usuarioId, ct);
        var agora = relogio.GetUtcNow();

        // Guarda as conquistas que acabaram de ser desbloqueadas.
        var salvas = await db.Conquistas.Where(c => c.UsuarioId == usuarioId).ToDictionaryAsync(c => c.Codigo, ct);
        var novas = new HashSet<string>();
        foreach (var def in Gamificacao.Conquistas)
        {
            var (atual, alvo) = def.Progresso(e);
            if (atual >= alvo && !salvas.ContainsKey(def.Codigo))
            {
                var nova = new ConquistaUsuario { UsuarioId = usuarioId, Codigo = def.Codigo, ConquistadaEm = agora };
                db.Conquistas.Add(nova);
                salvas[def.Codigo] = nova;
                novas.Add(def.Codigo);
            }
        }
        if (novas.Count > 0)
            await db.SaveChangesAsync(ct);

        var conquistas = Gamificacao.Conquistas.Select(def =>
        {
            var (atual, alvo) = def.Progresso(e);
            var salva = salvas.GetValueOrDefault(def.Codigo);
            return new ConquistaResposta(def.Codigo, def.Nome, def.Descricao, salva is not null, salva?.ConquistadaEm,
                novas.Contains(def.Codigo), Math.Min(atual, alvo), alvo);
        }).ToList();

        var pontos = Gamificacao.Pontos(e, conquistas.Count(c => c.Conquistada));

        var hoje = Calendario.Hoje(relogio);
        var perfil = await planos.PerfilAsync(usuarioId, ct);
        var primeiro = await db.Checkins.AsNoTracking().Where(c => c.UsuarioId == usuarioId).OrderBy(c => c.Data)
            .Select(c => (decimal?)c.PesoKg).FirstOrDefaultAsync(ct);
        MetaPeso? metaPeso = null;
        if (perfil?.PesoMetaKg is { } meta && primeiro is { } inicio && inicio != meta)
        {
            var pct = (int)Math.Clamp(Math.Round((inicio - perfil.PesoKg) / (inicio - meta) * 100), 0, 100);
            metaPeso = new MetaPeso(inicio, perfil.PesoKg, meta, pct);
        }

        var metaTreinos = (await db.PlanosTreino.AsNoTracking().Where(p => p.UsuarioId == usuarioId).Select(p => (int?)p.DiasPorSemana).FirstOrDefaultAsync(ct))
            ?? perfil?.DiasAcademiaPorSemana ?? 0;
        var sessoes = await db.SessoesTreino.AsNoTracking().Where(s => s.UsuarioId == usuarioId && s.FinalizadaEm != null)
            .Select(s => s.IniciadaEm).ToListAsync(ct);
        var (semanasAtual, _) = Gamificacao.SequenciaSemanas(
            sessoes.GroupBy(s => ResumoSemanal.InicioDaSemana(ParaData(s))).ToDictionary(g => g.Key, g => g.Count()),
            metaTreinos, ResumoSemanal.InicioDaSemana(hoje));

        return new ProgressoResposta(pontos, Gamificacao.CalcularNivel(pontos),
            new Sequencias(e.SequenciaAgua, e.SequenciaDiario, semanasAtual, e.SequenciaCheckins), metaPeso, e, conquistas);
    }
}
