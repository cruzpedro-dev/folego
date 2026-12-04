using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Folego.Api.Auth;
using Folego.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Folego.Api.Tests;

/// <summary>O que muda em produção: contêiner recriado a cada deploy e desligado sem uso, migração no deploy.</summary>
public class ImplantacaoTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    [Fact]
    public async Task Login_continua_valendo_numa_instancia_nova_da_API()
    {
        // Primeira instância: entra e pega o token.
        var c = fabrica.CreateClient();
        var email = $"teste-{Guid.NewGuid():N}@folego.dev";
        (await c.PostAsJsonAsync("/api/auth/registrar",
            new RegistroRequest("Pessoa Teste", email, "senha-forte-123", await fabrica.CriarConviteAsync()))).EnsureSuccessStatusCode();
        var tokens = await (await c.PostAsJsonAsync("/api/auth/entrar", new EntrarRequest(email, "senha-forte-123")))
            .Content.ReadFromJsonAsync<JsonElement>();

        // As chaves que assinam o token ficaram no banco, não no disco do contêiner.
        using (var escopo = fabrica.Services.CreateScope())
            Assert.NotEmpty(await escopo.ServiceProvider.GetRequiredService<FolegoDbContext>().DataProtectionKeys.ToListAsync());

        // Segunda instância (como depois de um deploy ou de acordar do zero), mesmo banco.
        await using var outra = fabrica.WithWebHostBuilder(_ => { });
        var c2 = outra.CreateClient();
        c2.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.OK, (await c2.GetAsync("/api/auth/eu")).StatusCode);

        var renovado = await c2.PostAsJsonAsync("/api/auth/renovar", new { refreshToken = tokens.GetProperty("refreshToken").GetString() });
        Assert.Equal(HttpStatusCode.OK, renovado.StatusCode);
    }

    [Fact]
    public async Task Migrar_num_banco_em_dia_nao_faz_nada()
    {
        Assert.Equal(0, await ComandoMigrar.ExecutarAsync(fabrica.Services));

        using var escopo = fabrica.Services.CreateScope();
        Assert.Empty(await escopo.ServiceProvider.GetRequiredService<FolegoDbContext>().Database.GetPendingMigrationsAsync());
    }
}
