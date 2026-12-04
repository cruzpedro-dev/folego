using System.Security.Claims;
using Folego.Api.Comum;
using Folego.Api.Data;
using Folego.Api.Perfis;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Habitos;

public record DiaHabitos(DateOnly Data, int AguaMl, decimal? SonoHoras, int? Passos);

public record MetasHabitos(int AguaMl, decimal SonoHoras, int Passos);

public record HabitosResposta(DateOnly Hoje, DiaHabitos Dia, MetasHabitos Metas, int SequenciaAgua, IReadOnlyList<DiaHabitos> Ultimos7Dias);

public record AguaRequest(int Ml, DateOnly? Data);

public record AtualizarDiaRequest(decimal? SonoHoras, int? Passos);

/// <summary>Água, sono e passos do dia, com metas e sequência de dias batendo a meta de água.</summary>
public static class HabitosEndpoints
{
    public static void MapHabitos(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/habitos").WithTags("Hábitos").RequireAuthorization();
        grupo.MapGet("/", ObterAsync);
        grupo.MapPost("/agua", AguaAsync);
        grupo.MapPut("/{data}", AtualizarDiaAsync);
    }

    private static DateOnly Hoje(TimeProvider relogio) => Calendario.Hoje(relogio);

    private static async Task<Ok<HabitosResposta>> ObterAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, ServicoPlano planos, TimeProvider relogio,
        CancellationToken ct, DateOnly? data = null)
    {
        var usuarioId = usuarios.GetUserId(principal)!;
        return TypedResults.Ok(await MontarAsync(db, planos, usuarioId, data ?? Hoje(relogio), Hoje(relogio), ct));
    }

    private static async Task<Results<Ok<HabitosResposta>, ValidationProblem>> AguaAsync(
        AguaRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, ServicoPlano planos,
        TimeProvider relogio, CancellationToken ct)
    {
        var hoje = Hoje(relogio);
        var data = req.Data ?? hoje;
        if (ValidarData(data, hoje) is { } erroData)
            return erroData;
        if (req.Ml is 0 or < -5000 or > 5000)
            return Erro("ml", "Informe de −5000 a 5000 ml (negativo para desfazer).");

        var usuarioId = usuarios.GetUserId(principal)!;
        var dia = await BuscarOuCriarAsync(db, usuarioId, data, ct);
        dia.AguaMl = Math.Clamp(dia.AguaMl + req.Ml, 0, RegrasHabitos.AguaMaximaPorDiaMl);
        dia.AtualizadoEm = relogio.GetUtcNow();
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(await MontarAsync(db, planos, usuarioId, data, hoje, ct));
    }

    private static async Task<Results<Ok<HabitosResposta>, ValidationProblem>> AtualizarDiaAsync(
        DateOnly data, AtualizarDiaRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db,
        ServicoPlano planos, TimeProvider relogio, CancellationToken ct)
    {
        var hoje = Hoje(relogio);
        if (ValidarData(data, hoje) is { } erroData)
            return erroData;

        var erros = new Dictionary<string, string[]>();
        if (req.SonoHoras is < 0 or > 24)
            erros["sonoHoras"] = ["Sono deve ficar entre 0 e 24 horas."];
        if (req.Passos is < 0 or > 200_000)
            erros["passos"] = ["Passos devem ficar entre 0 e 200.000."];
        if (erros.Count > 0)
            return TypedResults.ValidationProblem(erros);

        var usuarioId = usuarios.GetUserId(principal)!;
        var dia = await BuscarOuCriarAsync(db, usuarioId, data, ct);
        dia.SonoHoras = req.SonoHoras is { } sono ? Math.Round(sono, 1, MidpointRounding.AwayFromZero) : null;
        dia.Passos = req.Passos;
        dia.AtualizadoEm = relogio.GetUtcNow();
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(await MontarAsync(db, planos, usuarioId, data, hoje, ct));
    }

    private static ValidationProblem? ValidarData(DateOnly data, DateOnly hoje) =>
        Calendario.Editavel(data, hoje)
            ? null
            : Erro("data", $"Só dá para registrar de hoje até {Calendario.DiasEditaveis} dias atrás.");

    private static ValidationProblem Erro(string campo, string mensagem) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [mensagem] });

    private static async Task<RegistroDiario> BuscarOuCriarAsync(FolegoDbContext db, string usuarioId, DateOnly data, CancellationToken ct)
    {
        var dia = await db.RegistrosDiarios.FirstOrDefaultAsync(r => r.UsuarioId == usuarioId && r.Data == data, ct);
        if (dia is null)
        {
            dia = new RegistroDiario { UsuarioId = usuarioId, Data = data };
            db.RegistrosDiarios.Add(dia);
        }
        return dia;
    }

    private static async Task<HabitosResposta> MontarAsync(
        FolegoDbContext db, ServicoPlano planos, string usuarioId, DateOnly data, DateOnly hoje, CancellationToken ct)
    {
        var metas = await MetasAsync(planos, usuarioId, ct);

        var registros = await db.RegistrosDiarios.AsNoTracking()
            .Where(r => r.UsuarioId == usuarioId && r.Data >= hoje.AddDays(-Calendario.DiasEditaveis - 1))
            .ToListAsync(ct);

        DiaHabitos Dia(DateOnly d) =>
            registros.FirstOrDefault(r => r.Data == d) is { } r
                ? new DiaHabitos(d, r.AguaMl, r.SonoHoras, r.Passos)
                : new DiaHabitos(d, 0, null, null);

        var sequencia = RegrasHabitos.Sequencia(registros.Where(r => r.AguaMl >= metas.AguaMl).Select(r => r.Data), hoje);
        var ultimos7 = Enumerable.Range(0, 7).Select(i => Dia(hoje.AddDays(i - 6))).ToList();

        return new HabitosResposta(hoje, Dia(data), metas, sequencia, ultimos7);
    }

    /// <summary>Meta de água do plano (Fase 1); com plano bloqueado, 35 ml/kg; sem perfil, 2 litros.</summary>
    internal static async Task<MetasHabitos> MetasAsync(ServicoPlano planos, string usuarioId, CancellationToken ct)
    {
        var perfil = await planos.PerfilAsync(usuarioId, ct);
        var agua = perfil is null
            ? RegrasHabitos.AguaPadraoMl
            : planos.Calcular(perfil).Plano?.AguaMl
                ?? (int)(Math.Round((double)perfil.PesoKg * 35 / 50, MidpointRounding.AwayFromZero) * 50);

        return new MetasHabitos(agua, RegrasHabitos.SonoMetaHoras, RegrasHabitos.PassosMeta);
    }
}
