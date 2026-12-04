using Folego.Api.Auth;
using Folego.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

namespace Folego.Api.Demo;

/// <summary>
/// "Entrar como demonstração": entra na conta fictícia sem senha. Só funciona com <c>Demo:Habilitado = true</c>
/// e depois de rodar <c>criar-demo</c>.
/// </summary>
public static class DemoEndpoints
{
    public const string NomeComando = "criar-demo";

    public static void MapDemo(this IEndpointRouteBuilder app) =>
        app.MapPost("/api/auth/demo", EntrarAsync).WithTags("Auth").RequireRateLimiting(AuthEndpoints.PoliticaLimite);

    private static async Task<Results<EmptyHttpResult, ProblemHttpResult>> EntrarAsync(
        IConfiguration config, UserManager<Usuario> usuarios, SignInManager<Usuario> entrada)
    {
        if (!config.GetValue("Demo:Habilitado", false))
            return TypedResults.Problem("A demonstração não está disponível.", statusCode: StatusCodes.Status404NotFound);

        var demo = await usuarios.FindByEmailAsync(GeradorDemo.Email);
        if (demo is null)
            return TypedResults.Problem("A demonstração ainda não foi preparada.", statusCode: StatusCodes.Status404NotFound);

        entrada.AuthenticationScheme = IdentityConstants.BearerScheme;
        await entrada.SignInAsync(demo, isPersistent: false);
        return TypedResults.Empty;
    }

    /// <summary>dotnet run --project api/Folego.Api -- criar-demo</summary>
    public static async Task<int> ExecutarComandoAsync(IServiceProvider servicos)
    {
        using var escopo = servicos.CreateScope();
        var relogio = escopo.ServiceProvider.GetRequiredService<TimeProvider>();
        var usuario = await GeradorDemo.CriarAsync(escopo.ServiceProvider, Comum.Calendario.Hoje(relogio));

        // Calcula (e guarda) as conquistas da demo.
        var progresso = await escopo.ServiceProvider.GetRequiredService<Engajamento.ServicoProgresso>().ProgressoAsync(usuario.Id, default);

        Console.WriteLine();
        Console.WriteLine($"Demonstração criada: {GeradorDemo.Nome} ({GeradorDemo.Email}), {GeradorDemo.Semanas} semanas de dados.");
        Console.WriteLine($"Nível {progresso.Nivel.Numero} ({progresso.Nivel.Titulo}), {progresso.Pontos} pontos, "
            + $"{progresso.Conquistas.Count(c => c.Conquistada)} conquistas.");
        Console.WriteLine("Para entrar: POST /api/auth/demo (precisa de Demo:Habilitado = true).");
        return 0;
    }
}
