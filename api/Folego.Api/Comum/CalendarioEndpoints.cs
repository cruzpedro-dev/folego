using System.Globalization;
using System.Security.Claims;
using Folego.Api.Data;
using Folego.Api.Habitos;
using Folego.Api.Nutricao;
using Folego.Api.Perfis;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Comum;

public record DiaCalendario(
    DateOnly Data,
    int Treinos,
    IReadOnlyList<string> LetrasTreino,
    bool Checkin,
    int AguaMl,
    bool BateuAgua,
    int? Kcal,
    decimal? SonoHoras,
    int? Passos);

public record ResumoMes(int Treinos, int Checkins, int DiasMetaAgua, int DiasComDiario);

public record CalendarioResposta(string Mes, DateOnly Hoje, int MetaAguaMl, int? MetaKcal, ResumoMes Resumo, IReadOnlyList<DiaCalendario> Dias);

/// <summary>Visão do mês: o que foi feito em cada dia (treino, check-in, água, calorias, sono e passos).</summary>
public static class CalendarioEndpoints
{
    public static void MapCalendario(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/calendario", ObterAsync).WithTags("Calendário").RequireAuthorization();

    private static async Task<Results<Ok<CalendarioResposta>, ValidationProblem>> ObterAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, ServicoPlano planos, TimeProvider relogio,
        CancellationToken ct, string? mes = null)
    {
        var hoje = Calendario.Hoje(relogio);
        DateOnly inicio;
        if (mes is null)
            inicio = new DateOnly(hoje.Year, hoje.Month, 1);
        else if (!DateOnly.TryParseExact($"{mes}-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out inicio))
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["mes"] = ["Use o formato AAAA-MM."] });
        var fim = inicio.AddMonths(1).AddDays(-1);

        var usuarioId = usuarios.GetUserId(principal)!;

        // Sessões ficam em UTC: busca com folga de um dia e converte para a data de Brasília.
        var de = new DateTimeOffset(inicio.AddDays(-1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var ate = new DateTimeOffset(fim.AddDays(2).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var sessoes = (await db.SessoesTreino.AsNoTracking()
                .Where(s => s.UsuarioId == usuarioId && s.FinalizadaEm != null && s.IniciadaEm >= de && s.IniciadaEm < ate)
                .Select(s => new { s.IniciadaEm, s.LetraFicha })
                .ToListAsync(ct))
            .Select(s => (Data: DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(s.IniciadaEm, Calendario.FusoBrasil).DateTime), s.LetraFicha))
            .Where(s => s.Data >= inicio && s.Data <= fim)
            .ToList();

        var checkins = await db.Checkins.AsNoTracking()
            .Where(c => c.UsuarioId == usuarioId && c.Data >= inicio && c.Data <= fim)
            .Select(c => c.Data)
            .ToListAsync(ct);

        var habitos = await db.RegistrosDiarios.AsNoTracking()
            .Where(r => r.UsuarioId == usuarioId && r.Data >= inicio && r.Data <= fim)
            .ToListAsync(ct);

        var alimentos = await db.RegistrosAlimentos.AsNoTracking()
            .Where(r => r.UsuarioId == usuarioId && r.Data >= inicio && r.Data <= fim)
            .Select(r => new { r.Data, r.AlimentoId, r.Gramas })
            .ToListAsync(ct);
        var kcalPorDia = alimentos
            .GroupBy(r => r.Data)
            .ToDictionary(g => g.Key, g => (int)Math.Round(g.Sum(r =>
                CatalogoAlimentos.Buscar(r.AlimentoId) is { } a ? Nutrientes.De(a, r.Gramas).Kcal : 0), MidpointRounding.AwayFromZero));

        var perfil = await planos.PerfilAsync(usuarioId, ct);
        var plano = perfil is null ? null : planos.Calcular(perfil).Plano;
        var metaAgua = plano?.AguaMl
            ?? (perfil is null ? RegrasHabitos.AguaPadraoMl : (int)(Math.Round((double)perfil.PesoKg * 35 / 50, MidpointRounding.AwayFromZero) * 50));

        var dias = Enumerable.Range(0, fim.Day).Select(i =>
        {
            var d = inicio.AddDays(i);
            var h = habitos.FirstOrDefault(x => x.Data == d);
            var letras = sessoes.Where(s => s.Data == d).Select(s => s.LetraFicha).ToList();
            return new DiaCalendario(
                d,
                letras.Count,
                letras,
                checkins.Contains(d),
                h?.AguaMl ?? 0,
                (h?.AguaMl ?? 0) >= metaAgua,
                kcalPorDia.TryGetValue(d, out var kcal) ? kcal : null,
                h?.SonoHoras,
                h?.Passos);
        }).ToList();

        var resumo = new ResumoMes(
            dias.Sum(d => d.Treinos),
            dias.Count(d => d.Checkin),
            dias.Count(d => d.BateuAgua),
            dias.Count(d => d.Kcal is not null));

        return TypedResults.Ok(new CalendarioResposta(inicio.ToString("yyyy-MM"), hoje, metaAgua, plano?.MetaKcal, resumo, dias));
    }
}
