using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Folego.Api.Auth;

namespace Folego.Api.Tests;

/// <summary>Cadastro por convite, login, token e renovação.</summary>
public class AuthTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string SenhaBoa = "senha-forte-123";

    private readonly HttpClient _client = fabrica.CreateClient();

    private static string NovoEmail() => $"teste-{Guid.NewGuid():N}@folego.dev";

    private Task<HttpResponseMessage> RegistrarAsync(string email, string codigo, string senha = SenhaBoa, string nome = "Pessoa Teste") =>
        _client.PostAsJsonAsync("/api/auth/registrar", new RegistroRequest(nome, email, senha, codigo));

    private Task<HttpResponseMessage> EntrarAsync(string email, string senha = SenhaBoa) =>
        _client.PostAsJsonAsync("/api/auth/entrar", new EntrarRequest(email, senha));

    private async Task<Tokens> CadastrarEEntrarAsync(string email)
    {
        var codigo = await fabrica.CriarConviteAsync();
        (await RegistrarAsync(email, codigo)).EnsureSuccessStatusCode();
        var resposta = await EntrarAsync(email);
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<Tokens>())!;
    }

    private async Task<HttpResponseMessage> EuAsync(string? accessToken)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Get, "/api/auth/eu");
        if (accessToken is not null)
            pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await _client.SendAsync(pedido);
    }

    private static async Task<string> ErrosAsync(HttpResponseMessage resposta) =>
        JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement.GetProperty("errors").ToString();

    [Fact]
    public async Task Cadastro_com_convite_valido_cria_conta_e_permite_entrar()
    {
        var email = NovoEmail();
        var codigo = await fabrica.CriarConviteAsync();

        var cadastro = await RegistrarAsync(email, codigo, nome: "Pedro");
        Assert.Equal(HttpStatusCode.Created, cadastro.StatusCode);

        var entrada = await EntrarAsync(email);
        Assert.Equal(HttpStatusCode.OK, entrada.StatusCode);
        var tokens = await entrada.Content.ReadFromJsonAsync<Tokens>();
        Assert.False(string.IsNullOrEmpty(tokens?.AccessToken));
        Assert.False(string.IsNullOrEmpty(tokens?.RefreshToken));

        var eu = await EuAsync(tokens!.AccessToken);
        Assert.Equal(HttpStatusCode.OK, eu.StatusCode);
        var usuario = await eu.Content.ReadFromJsonAsync<UsuarioResposta>();
        Assert.Equal("Pedro", usuario?.Nome);
        Assert.Equal(email, usuario?.Email);
    }

    [Fact]
    public async Task Codigo_aceita_minusculas_e_sem_tracos()
    {
        var codigo = await fabrica.CriarConviteAsync();

        var cadastro = await RegistrarAsync(NovoEmail(), codigo.Replace("-", "").ToLowerInvariant());

        Assert.Equal(HttpStatusCode.Created, cadastro.StatusCode);
    }

    [Fact]
    public async Task Cadastro_sem_convite_valido_e_recusado()
    {
        var cadastro = await RegistrarAsync(NovoEmail(), "AAAA-BBBB-CCCC");

        Assert.Equal(HttpStatusCode.BadRequest, cadastro.StatusCode);
        Assert.Contains("codigoConvite", await ErrosAsync(cadastro));
    }

    [Fact]
    public async Task Convite_so_pode_ser_usado_uma_vez()
    {
        var codigo = await fabrica.CriarConviteAsync();
        (await RegistrarAsync(NovoEmail(), codigo)).EnsureSuccessStatusCode();

        var segundo = await RegistrarAsync(NovoEmail(), codigo);

        Assert.Equal(HttpStatusCode.BadRequest, segundo.StatusCode);
    }

    [Fact]
    public async Task Convite_expirado_e_recusado()
    {
        var codigo = await fabrica.CriarConviteAsync(validade: TimeSpan.FromSeconds(-1));

        var cadastro = await RegistrarAsync(NovoEmail(), codigo);

        Assert.Equal(HttpStatusCode.BadRequest, cadastro.StatusCode);
    }

    [Fact]
    public async Task Convite_de_um_email_nao_serve_para_outro()
    {
        var dono = NovoEmail();
        var codigo = await fabrica.CriarConviteAsync(email: dono);

        var outro = await RegistrarAsync(NovoEmail(), codigo);
        Assert.Equal(HttpStatusCode.BadRequest, outro.StatusCode);

        var certo = await RegistrarAsync(dono.ToUpperInvariant(), codigo);
        Assert.Equal(HttpStatusCode.Created, certo.StatusCode);
    }

    [Fact]
    public async Task Senha_fraca_e_recusada_e_o_convite_continua_valendo()
    {
        var email = NovoEmail();
        var codigo = await fabrica.CriarConviteAsync();

        var fraca = await RegistrarAsync(email, codigo, senha: "curta");
        Assert.Equal(HttpStatusCode.BadRequest, fraca.StatusCode);
        Assert.Contains("pelo menos 10 caracteres", await ErrosAsync(fraca));

        var deNovo = await RegistrarAsync(email, codigo);
        Assert.Equal(HttpStatusCode.Created, deNovo.StatusCode);
    }

    [Fact]
    public async Task Email_repetido_e_recusado()
    {
        var email = NovoEmail();
        (await RegistrarAsync(email, await fabrica.CriarConviteAsync())).EnsureSuccessStatusCode();

        var repetido = await RegistrarAsync(email, await fabrica.CriarConviteAsync());

        Assert.Equal(HttpStatusCode.BadRequest, repetido.StatusCode);
        Assert.Contains("Já existe uma conta", await ErrosAsync(repetido));
    }

    [Fact]
    public async Task Senha_errada_nao_entra()
    {
        var email = NovoEmail();
        await CadastrarEEntrarAsync(email);

        var entrada = await EntrarAsync(email, "senha-errada-999");

        Assert.Equal(HttpStatusCode.Unauthorized, entrada.StatusCode);
    }

    [Fact]
    public async Task Cinco_senhas_erradas_bloqueiam_a_conta()
    {
        var email = NovoEmail();
        await CadastrarEEntrarAsync(email);

        for (var i = 0; i < 5; i++)
            await EntrarAsync(email, "senha-errada-999");
        var comSenhaCerta = await EntrarAsync(email);

        Assert.Equal(HttpStatusCode.TooManyRequests, comSenhaCerta.StatusCode);
    }

    [Fact]
    public async Task Eu_sem_token_responde_401()
    {
        var eu = await EuAsync(accessToken: null);

        Assert.Equal(HttpStatusCode.Unauthorized, eu.StatusCode);
    }

    [Fact]
    public async Task Refresh_token_gera_token_novo()
    {
        var tokens = await CadastrarEEntrarAsync(NovoEmail());

        var renovacao = await _client.PostAsJsonAsync("/api/auth/renovar", new RenovarRequest(tokens.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, renovacao.StatusCode);
        var novos = await renovacao.Content.ReadFromJsonAsync<Tokens>();

        Assert.Equal(HttpStatusCode.OK, (await EuAsync(novos!.AccessToken)).StatusCode);
    }

    [Fact]
    public async Task Refresh_token_invalido_e_recusado()
    {
        var renovacao = await _client.PostAsJsonAsync("/api/auth/renovar", new RenovarRequest("lixo"));

        Assert.Equal(HttpStatusCode.Unauthorized, renovacao.StatusCode);
    }

    private sealed record Tokens(string AccessToken, string RefreshToken, long ExpiresIn);
}
