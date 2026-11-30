using System.Net;
using System.Net.Http.Json;

namespace Folego.Api.Tests;

/// <summary>Endpoints básicos: a API está de pé e fala com o banco.</summary>
public class ApiBasicaTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private readonly HttpClient _client = fabrica.CreateClient();

    [Fact]
    public async Task Health_responde_ok()
    {
        var resposta = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("Healthy", await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Health_ready_consegue_falar_com_o_banco()
    {
        var resposta = await _client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact]
    public async Task Status_devolve_nome_do_app()
    {
        var status = await _client.GetFromJsonAsync<StatusResposta>("/api/status");

        Assert.NotNull(status);
        Assert.Equal("Fôlego", status.App);
    }

    private sealed record StatusResposta(string App, string Versao);
}
