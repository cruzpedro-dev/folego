using System.Globalization;
using System.Security.Claims;
using Folego.Api.Comum;
using Folego.Api.Data;
using Folego.Api.Nutricao;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Economia;

/// <summary>Preços informados pela pessoa (um registro por usuário).</summary>
public class ConfiguracaoEconomia
{
    public required string UsuarioId { get; set; }

    public Usuario? Usuario { get; set; }

    public decimal? MensalidadeAcademia { get; set; }

    public decimal? PrecoDelivery { get; set; }

    public decimal? CustoRefeicaoCasa { get; set; }

    public DateTimeOffset AtualizadoEm { get; set; }
}

public class GastoSuplemento
{
    public int Id { get; set; }

    public required string UsuarioId { get; set; }

    public Usuario? Usuario { get; set; }

    public DateOnly Data { get; set; }

    public required string Descricao { get; set; }

    public decimal Valor { get; set; }
}

public record ConfigEconomiaDto(decimal? MensalidadeAcademia, decimal? PrecoDelivery, decimal? CustoRefeicaoCasa);

public record SuplementoRequest(DateOnly? Data, string Descricao, decimal Valor);

public record SuplementoItem(int Id, DateOnly Data, string Descricao, decimal Valor);

public record EconomiaResposta(
    string Mes,
    ConfigEconomiaDto Config,
    int TreinosNoMes,
    decimal? CustoPorTreino,
    int RefeicoesEmCasa,
    decimal? EconomiaDelivery,
    IReadOnlyList<SuplementoItem> Suplementos,
    decimal TotalSuplementos);

/// <summary>Custo por treino, economia cozinhando em casa e gastos com suplementos, por mês.</summary>
public static class EconomiaEndpoints
{
    private const decimal ValorMaximo = 100_000;

    public static void MapEconomia(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/economia").WithTags("Economia").RequireAuthorization();
        grupo.MapGet("/", ObterAsync);
        grupo.MapPut("/config", SalvarConfigAsync);
        grupo.MapPost("/suplementos", AdicionarSuplementoAsync);
        grupo.MapDelete("/suplementos/{id:int}", ApagarSuplementoAsync);
    }

    private static ValidationProblem Erro(string campo, string mensagem) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [mensagem] });

    private static bool Valido(decimal? v) => v is null or (>= 0 and <= ValorMaximo);

    private static decimal? Dinheiro(decimal? v) => v is { } x ? Math.Round(x, 2, MidpointRounding.AwayFromZero) : null;

    private static async Task<Results<Ok<EconomiaResposta>, ValidationProblem>> ObterAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, TimeProvider relogio, CancellationToken ct,
        string? mes = null)
    {
        var hoje = Calendario.Hoje(relogio);
        DateOnly inicio;
        if (mes is null)
            inicio = new DateOnly(hoje.Year, hoje.Month, 1);
        else if (!DateOnly.TryParseExact($"{mes}-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out inicio))
            return Erro("mes", "Use o formato AAAA-MM.");
        var fim = inicio.AddMonths(1).AddDays(-1);

        var usuarioId = usuarios.GetUserId(principal)!;
        var config = await db.ConfiguracoesEconomia.AsNoTracking().FirstOrDefaultAsync(c => c.UsuarioId == usuarioId, ct);

        var de = new DateTimeOffset(inicio.AddDays(-1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var ate = new DateTimeOffset(fim.AddDays(2).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var treinos = (await db.SessoesTreino.AsNoTracking()
                .Where(s => s.UsuarioId == usuarioId && s.FinalizadaEm != null && s.IniciadaEm >= de && s.IniciadaEm < ate)
                .Select(s => s.IniciadaEm)
                .ToListAsync(ct))
            .Select(i => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(i, Calendario.FusoBrasil).DateTime))
            .Count(d => d >= inicio && d <= fim);

        // Almoços e jantares registrados no diário contam como refeições feitas em casa.
        var refeicoesEmCasa = await db.RegistrosAlimentos.AsNoTracking()
            .Where(r => r.UsuarioId == usuarioId && r.Data >= inicio && r.Data <= fim
                && (r.Refeicao == Refeicao.Almoco || r.Refeicao == Refeicao.Jantar))
            .Select(r => new { r.Data, r.Refeicao })
            .Distinct()
            .CountAsync(ct);

        var suplementos = await db.GastosSuplementos.AsNoTracking()
            .Where(g => g.UsuarioId == usuarioId && g.Data >= inicio && g.Data <= fim)
            .OrderByDescending(g => g.Data).ThenByDescending(g => g.Id)
            .Select(g => new SuplementoItem(g.Id, g.Data, g.Descricao, g.Valor))
            .ToListAsync(ct);

        var custoPorTreino = config?.MensalidadeAcademia is { } mensalidade && treinos > 0 ? Dinheiro(mensalidade / treinos) : null;
        var economia = config is { PrecoDelivery: { } delivery, CustoRefeicaoCasa: { } casa }
            ? Dinheiro((delivery - casa) * refeicoesEmCasa)
            : null;

        return TypedResults.Ok(new EconomiaResposta(
            inicio.ToString("yyyy-MM"),
            new ConfigEconomiaDto(config?.MensalidadeAcademia, config?.PrecoDelivery, config?.CustoRefeicaoCasa),
            treinos,
            custoPorTreino,
            refeicoesEmCasa,
            economia,
            suplementos,
            suplementos.Sum(s => s.Valor)));
    }

    private static async Task<Results<Ok<ConfigEconomiaDto>, ValidationProblem>> SalvarConfigAsync(
        ConfigEconomiaDto req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, TimeProvider relogio,
        CancellationToken ct)
    {
        if (!Valido(req.MensalidadeAcademia) || !Valido(req.PrecoDelivery) || !Valido(req.CustoRefeicaoCasa))
            return Erro("valores", "Os valores devem ficar entre R$ 0 e R$ 100.000.");

        var usuarioId = usuarios.GetUserId(principal)!;
        var config = await db.ConfiguracoesEconomia.FirstOrDefaultAsync(c => c.UsuarioId == usuarioId, ct);
        if (config is null)
        {
            config = new ConfiguracaoEconomia { UsuarioId = usuarioId };
            db.ConfiguracoesEconomia.Add(config);
        }
        config.MensalidadeAcademia = Dinheiro(req.MensalidadeAcademia);
        config.PrecoDelivery = Dinheiro(req.PrecoDelivery);
        config.CustoRefeicaoCasa = Dinheiro(req.CustoRefeicaoCasa);
        config.AtualizadoEm = relogio.GetUtcNow();
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(new ConfigEconomiaDto(config.MensalidadeAcademia, config.PrecoDelivery, config.CustoRefeicaoCasa));
    }

    private static async Task<Results<Created<SuplementoItem>, ValidationProblem>> AdicionarSuplementoAsync(
        SuplementoRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, TimeProvider relogio,
        CancellationToken ct)
    {
        var hoje = Calendario.Hoje(relogio);
        var data = req.Data ?? hoje;
        if (data > hoje || data < hoje.AddYears(-1))
            return Erro("data", "Data deve ser de hoje até um ano atrás.");
        if (string.IsNullOrWhiteSpace(req.Descricao) || req.Descricao.Trim().Length > 80)
            return Erro("descricao", "Descreva o suplemento (até 80 caracteres).");
        if (req.Valor is <= 0 or > ValorMaximo)
            return Erro("valor", "Informe um valor maior que zero.");

        var gasto = new GastoSuplemento
        {
            UsuarioId = usuarios.GetUserId(principal)!,
            Data = data,
            Descricao = req.Descricao.Trim(),
            Valor = Dinheiro(req.Valor)!.Value,
        };
        db.GastosSuplementos.Add(gasto);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/economia/suplementos/{gasto.Id}", new SuplementoItem(gasto.Id, gasto.Data, gasto.Descricao, gasto.Valor));
    }

    private static async Task<Results<NoContent, NotFound>> ApagarSuplementoAsync(
        int id, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, CancellationToken ct)
    {
        var usuarioId = usuarios.GetUserId(principal)!;
        var apagados = await db.GastosSuplementos.Where(g => g.Id == id && g.UsuarioId == usuarioId).ExecuteDeleteAsync(ct);
        return apagados == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }
}
