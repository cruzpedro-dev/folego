using System.Security.Claims;
using Folego.Api.Comum;
using Folego.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

namespace Folego.Api.Engajamento;

public record DicasResposta(DateOnly Data, IReadOnlyList<Dica> Dicas);

/// <summary>Dicas do dia e resumo semanal (regras, sem IA).</summary>
public static class EngajamentoEndpoints
{
    public static void MapEngajamento(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/dicas", DicasAsync).WithTags("Dicas").RequireAuthorization();
        app.MapGet("/api/resumo-semanal", ResumoAsync).WithTags("Resumo semanal").RequireAuthorization();
    }

    private static async Task<Ok<DicasResposta>> DicasAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, ServicoMetricas metricas, TimeProvider relogio, CancellationToken ct)
    {
        var hoje = Calendario.Hoje(relogio);
        // A semana inteira até hoje (para contar treinos) inclui ontem.
        var de = new[] { ResumoSemanal.InicioDaSemana(hoje), hoje.AddDays(-1) }.Min();
        var m = await metricas.ColetarAsync(usuarios.GetUserId(principal)!, de, hoje, hoje, ct);
        return TypedResults.Ok(new DicasResposta(hoje, RegrasDicas.Gerar(m, hoje)));
    }

    /// <summary><c>semana=atual</c> (padrão) ou <c>anterior</c>.</summary>
    private static async Task<Results<Ok<Resumo>, ValidationProblem>> ResumoAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, ServicoMetricas metricas, TimeProvider relogio,
        CancellationToken ct, string semana = "atual")
    {
        if (semana is not ("atual" or "anterior"))
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["semana"] = ["Use atual ou anterior."] });

        var hoje = Calendario.Hoje(relogio);
        var inicio = ResumoSemanal.InicioDaSemana(hoje).AddDays(semana == "anterior" ? -7 : 0);
        var usuarioId = usuarios.GetUserId(principal)!;
        var usuario = await usuarios.FindByIdAsync(usuarioId);

        var m = await metricas.ColetarAsync(usuarioId, inicio, inicio.AddDays(6), hoje, ct);
        return TypedResults.Ok(ResumoSemanal.Montar(m, hoje, usuario?.Nome ?? ""));
    }
}
