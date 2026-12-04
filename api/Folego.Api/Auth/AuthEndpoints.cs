using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Folego.Api.Data;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Folego.Api.Auth;

public record RegistroRequest(string Nome, string Email, string Senha, string CodigoConvite);

public record EntrarRequest(string Email, string Senha);

public record RenovarRequest(string RefreshToken);

public record UsuarioResposta(string Id, string Nome, string Email);

/// <summary>
/// Cadastro (só com convite), login e renovação do token. O login devolve um token Bearer
/// (accessToken + refreshToken), porque o PWA (GitHub Pages) e a API (Azure) ficam em domínios diferentes.
/// </summary>
public static class AuthEndpoints
{
    /// <summary>Política de limite de tentativas (configurada no Program).</summary>
    public const string PoliticaLimite = "auth";

    public static RouteGroupBuilder MapAuth(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/auth").WithTags("Auth");

        grupo.MapPost("/registrar", RegistrarAsync).RequireRateLimiting(PoliticaLimite);
        grupo.MapPost("/entrar", EntrarAsync).RequireRateLimiting(PoliticaLimite);
        grupo.MapPost("/renovar", RenovarAsync).RequireRateLimiting(PoliticaLimite);
        grupo.MapGet("/eu", EuAsync).RequireAuthorization();

        return grupo;
    }

    private static async Task<Results<Created<UsuarioResposta>, ValidationProblem>> RegistrarAsync(
        RegistroRequest req,
        UserManager<Usuario> usuarios,
        ServicoConvites convites,
        FolegoDbContext db,
        TimeProvider relogio,
        CancellationToken ct)
    {
        var erros = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(req.Nome) || req.Nome.Trim().Length > 100)
            erros["nome"] = ["Informe seu nome (até 100 caracteres)."];
        if (string.IsNullOrWhiteSpace(req.Email) || !new EmailAddressAttribute().IsValid(req.Email.Trim()))
            erros["email"] = ["E-mail inválido."];
        if (string.IsNullOrWhiteSpace(req.CodigoConvite))
            erros["codigoConvite"] = ["Informe o código do convite."];
        if (erros.Count > 0)
            return TypedResults.ValidationProblem(erros);

        var email = req.Email.Trim();

        await using var transacao = await db.Database.BeginTransactionAsync(ct);

        if (!await convites.ReservarAsync(req.CodigoConvite, email, ct))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["codigoConvite"] = ["Convite inválido, expirado, já usado ou de outro e-mail."],
            });
        }

        var usuario = new Usuario
        {
            Nome = req.Nome.Trim(),
            UserName = email,
            Email = email,
            CriadoEm = relogio.GetUtcNow(),
        };

        var resultado = await usuarios.CreateAsync(usuario, req.Senha ?? "");
        if (!resultado.Succeeded)
        {
            // Sai sem Commit: a transação desfaz a reserva do convite.
            return TypedResults.ValidationProblem(resultado.Errors
                .GroupBy(e => e.Code.StartsWith("Password") ? "senha" : "email")
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
        }

        await convites.VincularUsuarioAsync(req.CodigoConvite, usuario.Id, ct);
        await transacao.CommitAsync(ct);

        return TypedResults.Created("/api/auth/eu", new UsuarioResposta(usuario.Id, usuario.Nome, email));
    }

    private static async Task<Results<EmptyHttpResult, ProblemHttpResult>> EntrarAsync(
        EntrarRequest req,
        SignInManager<Usuario> entrada)
    {
        entrada.AuthenticationScheme = IdentityConstants.BearerScheme;

        var resultado = await entrada.PasswordSignInAsync(
            req.Email?.Trim() ?? "", req.Senha ?? "", isPersistent: false, lockoutOnFailure: true);

        if (resultado.IsLockedOut)
        {
            return TypedResults.Problem(
                "Muitas tentativas erradas. Tente de novo em 15 minutos.",
                statusCode: StatusCodes.Status429TooManyRequests);
        }

        if (!resultado.Succeeded)
            return TypedResults.Problem("E-mail ou senha incorretos.", statusCode: StatusCodes.Status401Unauthorized);

        // O SignInManager já escreveu o token na resposta.
        return TypedResults.Empty;
    }

    private static async Task<Results<SignInHttpResult, ChallengeHttpResult>> RenovarAsync(
        RenovarRequest req,
        IOptionsMonitor<BearerTokenOptions> opcoesToken,
        SignInManager<Usuario> entrada,
        TimeProvider relogio)
    {
        var protetor = opcoesToken.Get(IdentityConstants.BearerScheme).RefreshTokenProtector;
        var ticket = protetor.Unprotect(req.RefreshToken);

        // Token inválido, vencido, ou senha trocada depois dele (security stamp) → precisa entrar de novo.
        if (ticket?.Properties.ExpiresUtc is not { } expira
            || relogio.GetUtcNow() >= expira
            || await entrada.ValidateSecurityStampAsync(ticket.Principal) is not { } usuario)
        {
            return TypedResults.Challenge();
        }

        var principal = await entrada.CreateUserPrincipalAsync(usuario);
        return TypedResults.SignIn(principal, authenticationScheme: IdentityConstants.BearerScheme);
    }

    private static async Task<Results<Ok<UsuarioResposta>, UnauthorizedHttpResult>> EuAsync(
        ClaimsPrincipal principal,
        UserManager<Usuario> usuarios)
    {
        if (await usuarios.GetUserAsync(principal) is not { } usuario)
            return TypedResults.Unauthorized();

        return TypedResults.Ok(new UsuarioResposta(usuario.Id, usuario.Nome, usuario.Email ?? ""));
    }
}
