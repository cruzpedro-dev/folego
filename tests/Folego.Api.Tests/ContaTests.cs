using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Folego.Api.Auth;
using Folego.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Folego.Api.Tests;

/// <summary>LGPD: exportar e apagar a conta.</summary>
public class ContaTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Senha = "senha-forte-123"; // a mesma de FabricaApi.CriarClienteLogadoAsync

    private static async Task PreencherAsync(HttpClient c)
    {
        (await c.PutAsJsonAsync("/api/perfil", new
        {
            dataNascimento = "1995-05-10", sexo = "Feminino", alturaCm = 165, pesoKg = 60,
            nivelAtividade = "Leve", objetivo = "Manter", diasAcademiaPorSemana = 3,
        })).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/checkins", new { pesoKg = 60 })).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/habitos/agua", new { ml = 500 })).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/diario", new { refeicao = "Almoco", alimentoId = 1, gramas = 100 })).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/exames", new
        {
            data = "2026-10-01",
            resultados = new[] { new { marcador = "ferritina", valor = 10, referenciaMin = 15, referenciaMax = 150 } },
        })).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Exportar_traz_todos_os_dados_em_json()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        await PreencherAsync(c);

        var resposta = await c.GetAsync("/api/conta/exportar");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("application/json", resposta.Content.Headers.ContentType?.MediaType);
        Assert.Contains("folego-meus-dados", resposta.Content.Headers.ContentDisposition?.FileName);
        var json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Pessoa Teste", json.GetProperty("conta").GetProperty("nome").GetString());
        Assert.Equal("Manter", json.GetProperty("perfil").GetProperty("objetivo").GetString());
        Assert.Equal(1, json.GetProperty("checkins").GetArrayLength());
        Assert.Equal("Arroz, integral, cozido", json.GetProperty("diario")[0].GetProperty("alimento").GetString());
        Assert.Equal("ferritina", json.GetProperty("exames")[0].GetProperty("resultados")[0].GetProperty("marcador").GetString());
    }

    [Fact]
    public async Task Apagar_conta_pede_a_senha_e_remove_tudo()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        await PreencherAsync(c);
        var id = (await c.GetFromJsonAsync<JsonElement>("/api/auth/eu")).GetProperty("id").GetString()!;

        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/conta/apagar", new { senha = "errada-errada" })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await c.PostAsJsonAsync("/api/conta/apagar", new { senha = Senha })).StatusCode);

        using var escopo = fabrica.Services.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<FolegoDbContext>();
        Assert.False(await db.Users.AnyAsync(u => u.Id == id));
        Assert.False(await db.Perfis.AnyAsync(p => p.UsuarioId == id));
        Assert.False(await db.Checkins.AnyAsync(x => x.UsuarioId == id));
        Assert.False(await db.RegistrosAlimentos.AnyAsync(x => x.UsuarioId == id));
        Assert.False(await db.Exames.AnyAsync(x => x.UsuarioId == id));
        Assert.False(await db.ResultadosExames.AnyAsync(x => x.Exame!.UsuarioId == id));

        // O token antigo não serve mais.
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/auth/eu")).StatusCode);
    }

    [Fact]
    public async Task Apagar_conta_desfaz_a_dupla_sem_apagar_o_parceiro()
    {
        var ana = await fabrica.CriarClienteLogadoAsync();
        var bia = await fabrica.CriarClienteLogadoAsync();
        var codigo = (await (await ana.PostAsync("/api/casal/convite", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("conviteCodigo").GetString();
        (await bia.PostAsJsonAsync("/api/casal/aceitar", new { codigo })).EnsureSuccessStatusCode();
        (await bia.PostAsJsonAsync("/api/casal/desafios", new { tipo = "Treinos", modo = "Competicao" })).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostAsJsonAsync("/api/conta/apagar", new { senha = Senha })).StatusCode);

        var daBia = await bia.GetFromJsonAsync<JsonElement>("/api/casal");
        Assert.Equal(JsonValueKind.Null, daBia.GetProperty("parceiro").ValueKind);
        Assert.Equal(HttpStatusCode.OK, (await bia.GetAsync("/api/auth/eu")).StatusCode);
    }
}

/// <summary>Fábrica com o limite real de tentativas, só para testar o 429.</summary>
public class FabricaApiComLimite : FabricaApi
{
    protected override int TentativasAuthPorMinuto => 3;
}

public class LimiteTentativasTests(FabricaApiComLimite fabrica) : IClassFixture<FabricaApiComLimite>
{
    [Fact]
    public async Task Muitas_tentativas_de_login_no_mesmo_minuto_sao_bloqueadas()
    {
        var c = fabrica.CreateClient();
        var pedido = new EntrarRequest("ninguem@folego.dev", "qualquer-coisa");

        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await c.PostAsJsonAsync("/api/auth/entrar", pedido)).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await c.PostAsJsonAsync("/api/auth/entrar", pedido)).StatusCode);
    }
}
