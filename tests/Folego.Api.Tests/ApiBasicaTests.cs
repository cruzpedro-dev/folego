using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Folego.Api.Tests;

/// <summary>Testes que sobem a API em memória (sem banco) e chamam os endpoints básicos.</summary>
public class ApiBasicaTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_responde_ok()
    {
        var resposta = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("Healthy", await resposta.Content.ReadAsStringAsync());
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
