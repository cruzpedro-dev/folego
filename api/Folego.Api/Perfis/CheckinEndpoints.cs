using System.Security.Claims;
using Folego.Api.Comum;
using Folego.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Perfis;

public record CheckinRequest(DateOnly? Data, decimal PesoKg, decimal? CinturaCm, string? Observacao);

public record CheckinItem(int Id, DateOnly Data, decimal PesoKg, decimal? CinturaCm, string? Observacao);

public record AjusteItem(DateOnly Data, int DeltaKcal, int AjusteTotalKcal, string Motivo);

public record CheckinsResposta(
    IReadOnlyList<CheckinItem> Checkins,
    DateOnly? ProximoCheckin,
    bool CheckinPendente,
    AnaliseTendencia Analise,
    int AjusteAtualKcal,
    IReadOnlyList<AjusteItem> Ajustes,
    ResultadoPlano? Plano);

/// <summary>Check-in semanal (peso e medidas) e o ajuste automático da meta de calorias.</summary>
public static class CheckinEndpoints
{
    public static void MapCheckins(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/checkins").WithTags("Check-in").RequireAuthorization();
        grupo.MapGet("/", ObterAsync);
        grupo.MapPost("/", RegistrarAsync);
        grupo.MapDelete("/{id:int}", ApagarAsync);
    }

    private static ValidationProblem Erro(string campo, string mensagem) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [mensagem] });

    private static async Task<Ok<CheckinsResposta>> ObterAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, ServicoPlano planos, TimeProvider relogio,
        CancellationToken ct) =>
        TypedResults.Ok(await MontarAsync(db, planos, usuarios.GetUserId(principal)!, Calendario.Hoje(relogio), ct));

    private static async Task<Results<Ok<CheckinsResposta>, ValidationProblem>> RegistrarAsync(
        CheckinRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, ServicoPlano planos,
        TimeProvider relogio, CancellationToken ct)
    {
        var hoje = Calendario.Hoje(relogio);
        var data = req.Data ?? hoje;
        if (!Calendario.Editavel(data, hoje))
            return Erro("data", $"Só dá para registrar de hoje até {Calendario.DiasEditaveis} dias atrás.");
        if (req.PesoKg is < 25 or > 350)
            return Erro("pesoKg", "Peso deve ficar entre 25 e 350 kg.");
        if (req.CinturaCm is < 40 or > 250)
            return Erro("cinturaCm", "Cintura deve ficar entre 40 e 250 cm.");
        if (req.Observacao?.Trim().Length > 300)
            return Erro("observacao", "Use até 300 caracteres.");

        var usuarioId = usuarios.GetUserId(principal)!;
        var perfil = await db.Perfis.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);
        if (perfil is null)
            return Erro("perfil", "Preencha o seu perfil antes do primeiro check-in.");

        // Um check-in por dia: registrar de novo no mesmo dia corrige o anterior.
        var checkin = await db.Checkins.FirstOrDefaultAsync(c => c.UsuarioId == usuarioId && c.Data == data, ct);
        if (checkin is null)
        {
            checkin = new CheckinSemanal { UsuarioId = usuarioId, Data = data, CriadoEm = relogio.GetUtcNow() };
            db.Checkins.Add(checkin);
        }
        checkin.PesoKg = Math.Round(req.PesoKg, 1, MidpointRounding.AwayFromZero);
        checkin.CinturaCm = req.CinturaCm is { } c ? Math.Round(c, 1, MidpointRounding.AwayFromZero) : null;
        checkin.Observacao = string.IsNullOrWhiteSpace(req.Observacao) ? null : req.Observacao.Trim();
        await db.SaveChangesAsync(ct);

        // O peso do perfil acompanha o check-in mais recente.
        var maisRecente = await db.Checkins.Where(x => x.UsuarioId == usuarioId).OrderByDescending(x => x.Data).FirstAsync(ct);
        if (perfil.PesoKg != maisRecente.PesoKg)
        {
            perfil.PesoKg = maisRecente.PesoKg;
            perfil.AtualizadoEm = relogio.GetUtcNow();
        }

        await AjustarAsync(db, perfil, hoje, ct);
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(await MontarAsync(db, planos, usuarioId, hoje, ct));
    }

    /// <summary>Roda a análise e, se pedir ajuste e já passou uma semana do último, aplica e guarda o motivo.</summary>
    internal static async Task AjustarAsync(FolegoDbContext db, Perfil perfil, DateOnly hoje, CancellationToken ct)
    {
        var pesos = await PesosAsync(db, perfil.UsuarioId, ct);
        var analise = PlanoAdaptativo.Analisar(perfil.Objetivo, pesos, hoje);
        if (analise.DeltaKcal == 0)
            return;

        var ultimo = await db.AjustesPlano.Where(a => a.UsuarioId == perfil.UsuarioId).MaxAsync(a => (DateOnly?)a.Data, ct);
        if (ultimo is { } u && hoje.DayNumber - u.DayNumber < PlanoAdaptativo.DiasEntreAjustes)
            return;

        var novo = PlanoAdaptativo.NovoAjuste(perfil.AjusteKcal, analise.DeltaKcal);
        if (novo == perfil.AjusteKcal)
            return;

        db.AjustesPlano.Add(new AjustePlano
        {
            UsuarioId = perfil.UsuarioId,
            Data = hoje,
            DeltaKcal = novo - perfil.AjusteKcal,
            AjusteTotalKcal = novo,
            Motivo = analise.Mensagem,
        });
        perfil.AjusteKcal = novo;
    }

    private static async Task<List<PesoNaData>> PesosAsync(FolegoDbContext db, string usuarioId, CancellationToken ct) =>
        (await db.Checkins.AsNoTracking().Where(c => c.UsuarioId == usuarioId).Select(c => new { c.Data, c.PesoKg }).ToListAsync(ct))
        .Select(c => new PesoNaData(c.Data, (double)c.PesoKg))
        .ToList();

    private static async Task<Results<NoContent, NotFound>> ApagarAsync(
        int id, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, CancellationToken ct)
    {
        var usuarioId = usuarios.GetUserId(principal)!;
        var apagados = await db.Checkins.Where(c => c.Id == id && c.UsuarioId == usuarioId).ExecuteDeleteAsync(ct);
        return apagados == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    private static async Task<CheckinsResposta> MontarAsync(
        FolegoDbContext db, ServicoPlano planos, string usuarioId, DateOnly hoje, CancellationToken ct)
    {
        var checkins = await db.Checkins.AsNoTracking()
            .Where(c => c.UsuarioId == usuarioId)
            .OrderByDescending(c => c.Data)
            .Take(26)
            .Select(c => new CheckinItem(c.Id, c.Data, c.PesoKg, c.CinturaCm, c.Observacao))
            .ToListAsync(ct);

        var ajustes = await db.AjustesPlano.AsNoTracking()
            .Where(a => a.UsuarioId == usuarioId)
            .OrderByDescending(a => a.Data).ThenByDescending(a => a.Id)
            .Take(10)
            .Select(a => new AjusteItem(a.Data, a.DeltaKcal, a.AjusteTotalKcal, a.Motivo))
            .ToListAsync(ct);

        var perfil = await planos.PerfilAsync(usuarioId, ct);
        var proximo = checkins.Count > 0 ? checkins[0].Data.AddDays(7) : (DateOnly?)null;
        var analise = PlanoAdaptativo.Analisar(perfil?.Objetivo ?? Objetivo.Manter,
            checkins.Select(c => new PesoNaData(c.Data, (double)c.PesoKg)).ToList(), hoje);

        return new CheckinsResposta(
            checkins,
            proximo,
            CheckinPendente: proximo is null || proximo <= hoje,
            analise,
            perfil?.AjusteKcal ?? 0,
            ajustes,
            perfil is null ? null : planos.Calcular(perfil));
    }
}
