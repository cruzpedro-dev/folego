using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Folego.Api.Auth;
using Folego.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Folego.Api.Tests;

/// <summary>
/// Sobe a API em memória com um banco só para os testes (criado no início, apagado no fim).
/// No PC usa o LocalDB; no GitHub Actions, o servidor da variável FOLEGO_TESTES_SQL.
/// </summary>
public class FabricaApi : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string ServidorPadrao =
        @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True";

    private readonly string _connectionString = new SqlConnectionStringBuilder(
        Environment.GetEnvironmentVariable("FOLEGO_TESTES_SQL") ?? ServidorPadrao)
    {
        InitialCatalog = $"Folego_Testes_{Guid.NewGuid():N}",
    }.ConnectionString;

    protected virtual int TentativasAuthPorMinuto => 100_000;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Folego", _connectionString);
        // Os testes criam muitas contas seguidas; o limite real (10 por minuto) tem um teste próprio.
        builder.UseSetting("Seguranca:TentativasAuthPorMinuto", TentativasAuthPorMinuto.ToString());
    }

    public async Task InitializeAsync()
    {
        using var escopo = Services.CreateScope();
        await escopo.ServiceProvider.GetRequiredService<FolegoDbContext>().Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        using (var escopo = Services.CreateScope())
        {
            await escopo.ServiceProvider.GetRequiredService<FolegoDbContext>().Database.EnsureDeletedAsync();
        }
        await base.DisposeAsync();
    }

    public async Task<string> CriarConviteAsync(string? email = null, TimeSpan? validade = null)
    {
        using var escopo = Services.CreateScope();
        return await escopo.ServiceProvider.GetRequiredService<ServicoConvites>().CriarAsync(email, validade);
    }

    /// <summary>Cria uma conta nova (com convite), entra e devolve um cliente já com o token.</summary>
    public async Task<HttpClient> CriarClienteLogadoAsync()
    {
        var client = CreateClient();
        var email = $"teste-{Guid.NewGuid():N}@folego.dev";
        const string senha = "senha-forte-123";

        (await client.PostAsJsonAsync("/api/auth/registrar",
            new RegistroRequest("Pessoa Teste", email, senha, await CriarConviteAsync()))).EnsureSuccessStatusCode();

        var entrada = await client.PostAsJsonAsync("/api/auth/entrar", new EntrarRequest(email, senha));
        entrada.EnsureSuccessStatusCode();
        var token = (await entrada.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
