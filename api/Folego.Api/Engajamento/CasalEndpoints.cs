using System.Security.Claims;
using System.Security.Cryptography;
using Folego.Api.Comum;
using Folego.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Engajamento;

public record DesafioRequest(TipoDesafio Tipo, ModoDesafio Modo, int? Alvo, int? Dias);

public record AceitarConviteRequest(string Codigo);

public record PlacarDesafio(
    int Id,
    TipoDesafio Tipo,
    string Nome,
    ModoDesafio Modo,
    int? Alvo,
    DateOnly Inicio,
    DateOnly Fim,
    bool Encerrado,
    int Eu,
    int Parceiro,
    int Total,
    string? Resultado);

public record CasalResposta(
    string? Parceiro,
    DateTimeOffset? Desde,
    string? ConviteCodigo,
    DateTimeOffset? ConviteExpiraEm,
    IReadOnlyList<PlacarDesafio> Desafios,
    string Privacidade);

/// <summary>
/// Modo casal: duas contas formam uma dupla (por convite) e fazem desafios. O parceiro vê só o seu nome e os números
/// dos desafios — nunca peso, dieta, exames ou outros dados.
/// </summary>
public static class CasalEndpoints
{
    private const string Alfabeto = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    private const int MaximoDesafiosAtivos = 3;

    public const string AvisoPrivacidade =
        "Na dupla, cada um vê apenas o nome do outro e os números dos desafios (dias na meta de água, treinos, passos ou "
        + "dias de diário). Peso, refeições, exames e o resto dos dados continuam só seus.";

    public static void MapCasal(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/progresso", async (ClaimsPrincipal p, UserManager<Usuario> u, ServicoProgresso servico, CancellationToken ct) =>
            TypedResults.Ok(await servico.ProgressoAsync(u.GetUserId(p)!, ct))).WithTags("Progresso").RequireAuthorization();

        var grupo = app.MapGroup("/api/casal").WithTags("Modo casal").RequireAuthorization();
        grupo.MapGet("/", ObterAsync);
        grupo.MapPost("/convite", ConvidarAsync);
        grupo.MapPost("/aceitar", AceitarAsync);
        grupo.MapDelete("/", DesfazerAsync);
        grupo.MapPost("/desafios", CriarDesafioAsync);
        grupo.MapDelete("/desafios/{id:int}", ApagarDesafioAsync);
    }

    public static string NomeDesafio(TipoDesafio t, ModoDesafio m) => (t, m) switch
    {
        (TipoDesafio.Agua, ModoDesafio.Competicao) => "Quem bate a meta de água em mais dias",
        (TipoDesafio.Treinos, ModoDesafio.Competicao) => "Quem treina mais",
        (TipoDesafio.Passos, ModoDesafio.Competicao) => "Quem anda mais",
        (TipoDesafio.Diario, ModoDesafio.Competicao) => "Quem registra mais dias de alimentação",
        (TipoDesafio.Agua, _) => "Juntos na meta de água",
        (TipoDesafio.Treinos, _) => "Treinos em dupla",
        (TipoDesafio.Passos, _) => "Passos em dupla",
        _ => "Diário em dupla",
    };

    private static ProblemHttpResult Conflito(string msg) => TypedResults.Problem(msg, statusCode: StatusCodes.Status409Conflict);

    private static ValidationProblem Erro(string campo, string msg) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [msg] });

    private static Task<Parceria?> ParceriaAsync(FolegoDbContext db, string usuarioId, CancellationToken ct) =>
        db.Parcerias.Include(p => p.Desafios).FirstOrDefaultAsync(p => p.UsuarioAId == usuarioId || p.UsuarioBId == usuarioId, ct);

    private static async Task<int> ValorAsync(ServicoMetricas metricas, string usuarioId, Desafio d, DateOnly hoje, CancellationToken ct)
    {
        if (d.Inicio > hoje)
            return 0;
        var m = await metricas.ColetarAsync(usuarioId, d.Inicio, d.Fim < hoje ? d.Fim : hoje, hoje, ct);
        return d.Tipo switch
        {
            TipoDesafio.Agua => m.Dias.Count(x => x.AguaMl >= m.Metas.AguaMl),
            TipoDesafio.Treinos => m.Dias.Sum(x => x.Treinos),
            TipoDesafio.Passos => m.Dias.Sum(x => x.Passos ?? 0),
            _ => m.Dias.Count(x => x.ItensDiario >= 2),
        };
    }

    private static async Task<Ok<CasalResposta>> ObterAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, ServicoMetricas metricas, TimeProvider relogio,
        CancellationToken ct)
    {
        var usuarioId = usuarios.GetUserId(principal)!;
        var hoje = Calendario.Hoje(relogio);
        var parceria = await ParceriaAsync(db, usuarioId, ct);

        if (parceria is null)
        {
            var convite = await db.ConvitesParceria.AsNoTracking()
                .Where(c => c.UsuarioId == usuarioId && c.ExpiraEm > relogio.GetUtcNow())
                .OrderByDescending(c => c.ExpiraEm)
                .FirstOrDefaultAsync(ct);
            return TypedResults.Ok(new CasalResposta(null, null, convite?.Codigo, convite?.ExpiraEm, [], AvisoPrivacidade));
        }

        var parceiroId = parceria.Parceiro(usuarioId);
        var parceiro = await usuarios.FindByIdAsync(parceiroId);
        var placares = new List<PlacarDesafio>();
        foreach (var d in parceria.Desafios.OrderByDescending(d => d.Inicio).ThenByDescending(d => d.Id).Take(10))
        {
            var eu = await ValorAsync(metricas, usuarioId, d, hoje, ct);
            var ele = await ValorAsync(metricas, parceiroId, d, hoje, ct);
            var encerrado = d.Fim < hoje;
            string? resultado = d.Modo == ModoDesafio.Cooperacao
                ? (eu + ele >= d.Alvo ? "Meta batida juntos!" : encerrado ? "Não bateram a meta desta vez" : null)
                : !encerrado ? null : eu > ele ? "Você venceu" : eu < ele ? $"{parceiro?.Nome.Split(' ')[0]} venceu" : "Empate";
            placares.Add(new PlacarDesafio(d.Id, d.Tipo, NomeDesafio(d.Tipo, d.Modo), d.Modo, d.Alvo, d.Inicio, d.Fim, encerrado,
                eu, ele, eu + ele, resultado));
        }

        return TypedResults.Ok(new CasalResposta(parceiro?.Nome, parceria.CriadaEm, null, null, placares, AvisoPrivacidade));
    }

    private static async Task<Results<Ok<CasalResposta>, ProblemHttpResult>> ConvidarAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, ServicoMetricas metricas, TimeProvider relogio,
        CancellationToken ct)
    {
        var usuarioId = usuarios.GetUserId(principal)!;
        if (Demo.GeradorDemo.EhDemo(await usuarios.GetUserAsync(principal)))
            return Conflito("A conta de demonstração não forma dupla.");
        if (await ParceriaAsync(db, usuarioId, ct) is not null)
            return Conflito("Você já está numa dupla. Desfaça a dupla atual antes de convidar outra pessoa.");

        // Um convite ativo por vez: gerar de novo troca o código.
        await db.ConvitesParceria.Where(c => c.UsuarioId == usuarioId).ExecuteDeleteAsync(ct);
        db.ConvitesParceria.Add(new ConviteParceria
        {
            UsuarioId = usuarioId,
            Codigo = RandomNumberGenerator.GetString(Alfabeto, 6),
            ExpiraEm = relogio.GetUtcNow().AddDays(7),
        });
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok((await ObterAsync(principal, usuarios, db, metricas, relogio, ct)).Value!);
    }

    private static async Task<Results<Ok<CasalResposta>, ValidationProblem, ProblemHttpResult>> AceitarAsync(
        AceitarConviteRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db,
        ServicoMetricas metricas, TimeProvider relogio, CancellationToken ct)
    {
        var usuarioId = usuarios.GetUserId(principal)!;
        if (Demo.GeradorDemo.EhDemo(await usuarios.GetUserAsync(principal)))
            return Conflito("A conta de demonstração não forma dupla.");
        var codigo = new string((req.Codigo ?? "").Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

        var convite = await db.ConvitesParceria.FirstOrDefaultAsync(c => c.Codigo == codigo && c.ExpiraEm > relogio.GetUtcNow(), ct);
        if (convite is null)
            return Erro("codigo", "Código inválido ou vencido.");
        if (convite.UsuarioId == usuarioId)
            return Erro("codigo", "Esse código é seu: mande para a outra pessoa aceitar.");
        if (await ParceriaAsync(db, usuarioId, ct) is not null || await ParceriaAsync(db, convite.UsuarioId, ct) is not null)
            return Conflito("Uma das duas pessoas já está em outra dupla.");

        db.Parcerias.Add(new Parceria { UsuarioAId = convite.UsuarioId, UsuarioBId = usuarioId, CriadaEm = relogio.GetUtcNow() });
        db.ConvitesParceria.Remove(convite);
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok((await ObterAsync(principal, usuarios, db, metricas, relogio, ct)).Value!);
    }

    private static async Task<Results<NoContent, NotFound>> DesfazerAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, CancellationToken ct)
    {
        var parceria = await ParceriaAsync(db, usuarios.GetUserId(principal)!, ct);
        if (parceria is null)
            return TypedResults.NotFound();
        db.Parcerias.Remove(parceria); // os desafios vão junto
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>Desafio a partir de hoje: por padrão até domingo (fim da semana), ou por <c>dias</c> (1 a 31).</summary>
    private static async Task<Results<Ok<CasalResposta>, ValidationProblem, ProblemHttpResult, NotFound>> CriarDesafioAsync(
        DesafioRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, ServicoMetricas metricas,
        TimeProvider relogio, CancellationToken ct)
    {
        var usuarioId = usuarios.GetUserId(principal)!;
        var parceria = await ParceriaAsync(db, usuarioId, ct);
        if (parceria is null)
            return TypedResults.NotFound();

        if (!Enum.IsDefined(req.Tipo) || !Enum.IsDefined(req.Modo))
            return Erro("tipo", "Escolha o tipo e o modo do desafio.");
        if (req.Modo == ModoDesafio.Cooperacao && req.Alvo is not (> 0 and <= 10_000_000))
            return Erro("alvo", "Na cooperação, informe a meta que vocês dois vão somar.");
        if (req.Dias is < 1 or > 31)
            return Erro("dias", "O desafio dura de 1 a 31 dias.");

        var hoje = Calendario.Hoje(relogio);
        if (parceria.Desafios.Count(d => d.Fim >= hoje) >= MaximoDesafiosAtivos)
            return Conflito($"Já há {MaximoDesafiosAtivos} desafios em andamento. Espere um terminar ou apague um.");

        var fim = req.Dias is { } dias ? hoje.AddDays(dias - 1) : ResumoSemanal.InicioDaSemana(hoje).AddDays(6);
        parceria.Desafios.Add(new Desafio
        {
            Tipo = req.Tipo,
            Modo = req.Modo,
            Alvo = req.Modo == ModoDesafio.Cooperacao ? req.Alvo : null,
            Inicio = hoje,
            Fim = fim,
            CriadoPorId = usuarioId,
            CriadoEm = relogio.GetUtcNow(),
        });
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok((await ObterAsync(principal, usuarios, db, metricas, relogio, ct)).Value!);
    }

    private static async Task<Results<NoContent, NotFound>> ApagarDesafioAsync(
        int id, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, CancellationToken ct)
    {
        var parceria = await ParceriaAsync(db, usuarios.GetUserId(principal)!, ct);
        var desafio = parceria?.Desafios.FirstOrDefault(d => d.Id == id);
        if (desafio is null)
            return TypedResults.NotFound();
        db.Desafios.Remove(desafio);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }
}
