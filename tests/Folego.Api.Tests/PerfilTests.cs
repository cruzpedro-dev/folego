using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Folego.Api.Tests;

/// <summary>Salvar o perfil e calcular o plano pela API (enums vão como texto, igual ao PWA).</summary>
public class PerfilTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private static readonly TimeZoneInfo FusoBrasil = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    private static DateOnly Hoje => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, FusoBrasil).DateTime);

    /// <summary>Homem de 30 anos (fez aniversário ontem), 180 cm, 80 kg, moderado, quer emagrecer.</summary>
    private static Dictionary<string, object?> PerfilValido() => new()
    {
        ["dataNascimento"] = Hoje.AddYears(-30).AddDays(-1).ToString("yyyy-MM-dd"),
        ["sexo"] = "Masculino",
        ["alturaCm"] = 180,
        ["pesoKg"] = 80.04m,
        ["pesoMetaKg"] = 75m,
        ["nivelAtividade"] = "Moderado",
        ["objetivo"] = "Emagrecer",
        ["diasAcademiaPorSemana"] = 4,
        ["vegetariano"] = false,
        ["vegano"] = false,
        ["semLactose"] = true,
        ["semGluten"] = false,
        ["alergias"] = "  amendoim  ",
        ["gestanteOuAmamentando"] = false,
        ["condicaoSaudeDieta"] = false,
        ["historicoTranstornoAlimentar"] = false,
    };

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage resposta) =>
        JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;

    [Fact]
    public async Task Sem_token_responde_401()
    {
        var client = fabrica.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/perfil")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync("/api/perfil", PerfilValido())).StatusCode);
    }

    [Fact]
    public async Task Conta_nova_ainda_nao_tem_perfil_nem_plano()
    {
        var client = await fabrica.CriarClienteLogadoAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/perfil")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/perfil/plano")).StatusCode);
    }

    [Fact]
    public async Task Salvar_e_ler_o_perfil()
    {
        var client = await fabrica.CriarClienteLogadoAsync();

        var salvar = await client.PutAsJsonAsync("/api/perfil", PerfilValido());
        Assert.Equal(HttpStatusCode.OK, salvar.StatusCode);

        var perfil = await JsonAsync(await client.GetAsync("/api/perfil"));
        Assert.Equal(30, perfil.GetProperty("idade").GetInt32());
        Assert.Equal("Masculino", perfil.GetProperty("sexo").GetString());
        Assert.Equal("Emagrecer", perfil.GetProperty("objetivo").GetString());
        Assert.Equal(80.0m, perfil.GetProperty("pesoKg").GetDecimal());
        Assert.Equal("amendoim", perfil.GetProperty("alergias").GetString());
    }

    [Fact]
    public async Task Salvar_de_novo_atualiza_o_mesmo_perfil()
    {
        var client = await fabrica.CriarClienteLogadoAsync();
        (await client.PutAsJsonAsync("/api/perfil", PerfilValido())).EnsureSuccessStatusCode();

        var novo = PerfilValido();
        novo["pesoKg"] = 78.5m;
        novo["objetivo"] = "Manter";
        (await client.PutAsJsonAsync("/api/perfil", novo)).EnsureSuccessStatusCode();

        var perfil = await JsonAsync(await client.GetAsync("/api/perfil"));
        Assert.Equal(78.5m, perfil.GetProperty("pesoKg").GetDecimal());
        Assert.Equal("Manter", perfil.GetProperty("objetivo").GetString());
    }

    [Fact]
    public async Task Valores_fora_da_faixa_sao_recusados()
    {
        var client = await fabrica.CriarClienteLogadoAsync();
        var perfil = PerfilValido();
        perfil["alturaCm"] = 50;
        perfil["pesoKg"] = 500;
        perfil["diasAcademiaPorSemana"] = 9;
        perfil["dataNascimento"] = Hoje.AddDays(1).ToString("yyyy-MM-dd");

        var resposta = await client.PutAsJsonAsync("/api/perfil", perfil);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var erros = (await JsonAsync(resposta)).GetProperty("errors");
        Assert.True(erros.TryGetProperty("alturaCm", out _));
        Assert.True(erros.TryGetProperty("pesoKg", out _));
        Assert.True(erros.TryGetProperty("diasAcademiaPorSemana", out _));
        Assert.True(erros.TryGetProperty("dataNascimento", out _));
    }

    [Fact]
    public async Task Opcao_que_nao_existe_e_recusada()
    {
        var client = await fabrica.CriarClienteLogadoAsync();
        var perfil = PerfilValido();
        perfil["objetivo"] = "FicarMonstro";

        var resposta = await client.PutAsJsonAsync("/api/perfil", perfil);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Plano_sai_do_perfil_salvo()
    {
        var client = await fabrica.CriarClienteLogadoAsync();
        (await client.PutAsJsonAsync("/api/perfil", PerfilValido())).EnsureSuccessStatusCode();

        var resultado = await JsonAsync(await client.GetAsync("/api/perfil/plano"));

        // Mesmos números do CalculadoraPlanoTests (homem 30 anos, 180 cm, 80 kg, moderado, emagrecer).
        Assert.Equal(JsonValueKind.Null, resultado.GetProperty("bloqueio").ValueKind);
        var plano = resultado.GetProperty("plano");
        Assert.Equal(2260, plano.GetProperty("metaKcal").GetInt32());
        Assert.Equal(160, plano.GetProperty("macros").GetProperty("proteinaG").GetInt32());
        Assert.Equal(24.7, resultado.GetProperty("imc").GetDouble());
    }

    [Fact]
    public async Task Gestante_nao_recebe_plano()
    {
        var client = await fabrica.CriarClienteLogadoAsync();
        var perfil = PerfilValido();
        perfil["sexo"] = "Feminino";
        perfil["gestanteOuAmamentando"] = true;
        (await client.PutAsJsonAsync("/api/perfil", perfil)).EnsureSuccessStatusCode();

        var resultado = await JsonAsync(await client.GetAsync("/api/perfil/plano"));

        Assert.Equal(JsonValueKind.Null, resultado.GetProperty("plano").ValueKind);
        Assert.Contains("gravidez", resultado.GetProperty("bloqueio").GetString());
    }

    [Fact]
    public async Task Gestante_so_vale_para_sexo_feminino()
    {
        var client = await fabrica.CriarClienteLogadoAsync();
        var perfil = PerfilValido();
        perfil["gestanteOuAmamentando"] = true;
        (await client.PutAsJsonAsync("/api/perfil", perfil)).EnsureSuccessStatusCode();

        var salvo = await JsonAsync(await client.GetAsync("/api/perfil"));

        Assert.False(salvo.GetProperty("gestanteOuAmamentando").GetBoolean());
    }

    [Fact]
    public async Task Cada_pessoa_ve_so_o_proprio_perfil()
    {
        var ana = await fabrica.CriarClienteLogadoAsync();
        var bia = await fabrica.CriarClienteLogadoAsync();
        (await ana.PutAsJsonAsync("/api/perfil", PerfilValido())).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.NotFound, (await bia.GetAsync("/api/perfil")).StatusCode);
    }
}
