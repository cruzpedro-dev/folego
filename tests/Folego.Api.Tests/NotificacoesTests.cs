using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Folego.Api.Data;
using Folego.Api.Notificacoes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Folego.Api.Tests;

/// <summary>Criptografia do Web Push (RFC 8291) e assinatura VAPID (RFC 8292), sem banco.</summary>
public class CriptografiaPushTests
{
    /// <summary>Exemplo da RFC 8291, seção 5 e apêndice A: mesmas chaves e salt têm que dar exatamente os mesmos bytes.</summary>
    [Fact]
    public void Cifra_igual_ao_exemplo_da_RFC_8291()
    {
        var texto = Encoding.ASCII.GetBytes("When I grow up, I want to be a watermelon");
        var auth = Base64Url.Decodificar("BTBZMqHH6r4Tts7J_aSIgg");
        var navegador = Base64Url.Decodificar("BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4");
        var servidorPublica = Base64Url.Decodificar("BP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A8");
        using var servidor = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            D = Base64Url.Decodificar("yfWPiYE-n46HLnH0KqZOF1fJJU3MYrct3AELtAQ-oRw"),
            Q = new ECPoint { X = servidorPublica[1..33], Y = servidorPublica[33..65] },
        });

        var corpo = CriptografiaPush.Criptografar(texto, navegador, auth, servidor, Base64Url.Decodificar("DGv6ra1nlYgDCS1FRnbzlw"));

        const string esperado =
            "DGv6ra1nlYgDCS1FRnbzlwAAEABBBP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27ml" +
            "mlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A_yl95bQpu6cVPT" +
            "pK4Mqgkf1CXztLVBSt2Ks3oZwbuwXPXLWyouBWLVWGNWQexSgSxsj_Qulcy4a-fN";
        Assert.Equal(esperado, Base64Url.Codificar(corpo));
    }

    [Fact]
    public void Navegador_decifra_a_mensagem_com_a_propria_chave()
    {
        var navegador = new NavegadorDeTeste();
        var texto = Encoding.UTF8.GetBytes("""{"titulo":"Fôlego","corpo":"Água!"}""");

        var corpo = CriptografiaPush.Criptografar(texto, navegador.ChavePublica, navegador.Auth);

        Assert.Equal(texto, navegador.Decifrar(corpo));
        // Cada envio usa salt e chave temporária novos: a mesma mensagem nunca sai igual.
        Assert.NotEqual(corpo, CriptografiaPush.Criptografar(texto, navegador.ChavePublica, navegador.Auth));
    }

    [Fact]
    public void Mensagem_grande_demais_e_recusada()
    {
        var navegador = new NavegadorDeTeste();
        Assert.Throws<ArgumentException>(() =>
            CriptografiaPush.Criptografar(new byte[CriptografiaPush.TamanhoMaximoTexto + 1], navegador.ChavePublica, navegador.Auth));
    }

    [Fact]
    public void Chave_fora_da_curva_e_recusada()
    {
        var chave = new NavegadorDeTeste().ChavePublica;
        chave[64] ^= 0x01; // muda o Y: o ponto sai da curva P-256
        Assert.ThrowsAny<CryptographicException>(() => CriptografiaPush.ImportarChavePublica(chave));
    }

    [Fact]
    public void Vapid_assina_um_JWT_que_confere_com_a_chave_publica()
    {
        var (publica, privada) = Vapid.GerarChaves();
        using var vapid = new Vapid(publica, privada, "mailto:contato@folego.invalid");
        var agora = new DateTimeOffset(2026, 12, 2, 18, 0, 0, TimeSpan.Zero);

        var cabecalho = vapid.Autorizacao(new Uri("https://fcm.googleapis.com/fcm/send/abc123"), agora);

        Assert.StartsWith("vapid t=", cabecalho);
        Assert.EndsWith($", k={publica}", cabecalho);
        var jwt = cabecalho["vapid t=".Length..cabecalho.IndexOf(',')];
        var partes = jwt.Split('.');
        Assert.Equal(3, partes.Length);

        var cabecalhoJwt = JsonDocument.Parse(Base64Url.Decodificar(partes[0])).RootElement;
        Assert.Equal("ES256", cabecalhoJwt.GetProperty("alg").GetString());
        var corpo = JsonDocument.Parse(Base64Url.Decodificar(partes[1])).RootElement;
        Assert.Equal("https://fcm.googleapis.com", corpo.GetProperty("aud").GetString());
        Assert.Equal(agora.AddHours(12).ToUnixTimeSeconds(), corpo.GetProperty("exp").GetInt64());
        Assert.Equal("mailto:contato@folego.invalid", corpo.GetProperty("sub").GetString());

        var bytesPublica = Base64Url.Decodificar(publica);
        using var verificador = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = bytesPublica[1..33], Y = bytesPublica[33..65] },
        });
        Assert.True(verificador.VerifyData(Encoding.ASCII.GetBytes($"{partes[0]}.{partes[1]}"), Base64Url.Decodificar(partes[2]),
            HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
    }

    [Theory]
    [InlineData("https://fcm.googleapis.com/fcm/send/abc", true)]
    [InlineData("https://updates.push.services.mozilla.com/wpush/v2/abc", true)]
    [InlineData("https://web.push.apple.com/abc", true)]
    [InlineData("https://wns2-bl2p.notify.windows.com/w/?token=abc", true)]
    [InlineData("http://fcm.googleapis.com/fcm/send/abc", false)]         // sem HTTPS
    [InlineData("https://fcm.googleapis.com.exemplo.com/abc", false)]      // parece, mas não é
    [InlineData("https://exemplofcm.googleapis.com/abc", false)]           // não é subdomínio do fcm
    [InlineData("https://notfcm.googleapis.com.evil/abc", false)]
    [InlineData("https://fcm.googleapis.com:8443/abc", false)]             // porta fora do padrão
    [InlineData("https://usuario@fcm.googleapis.com/abc", false)]
    [InlineData("https://localhost/abc", false)]
    [InlineData("https://169.254.169.254/metadata", false)]
    [InlineData("nao e endereco", false)]
    public void So_aceita_servicos_de_push_conhecidos(string endpoint, bool aceito)
    {
        using var config = new ConfiguracaoPush(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        Assert.Equal(aceito, config.EnderecoPermitido(endpoint));
    }
}

/// <summary>Regras dos lembretes (sem banco). Quarta-feira, 02/12/2026.</summary>
public class RegrasLembretesTests
{
    private static SituacaoLembretes Situacao(
        string hora = "15:00", int aguaHoje = 0, int metaAgua = 2400, int? treinosPorSemana = 4, int treinosNaSemana = 1,
        bool treinouHoje = false, bool treinouOntem = false, bool temPerfil = true, DateOnly? ultimoCheckin = null,
        DateOnly? dia = null, PreferenciasLembretes? preferencias = null) =>
        new((dia ?? new DateOnly(2026, 12, 2)).ToDateTime(TimeOnly.Parse(hora)),
            preferencias ?? new PreferenciasLembretes { UsuarioId = "x" },
            aguaHoje, metaAgua, treinosPorSemana, treinosNaSemana, treinouHoje, treinouOntem, temPerfil, ultimoCheckin);

    [Fact]
    public void Agua_avisa_quem_esta_atras_do_ritmo()
    {
        // 9h–21h, de 2 em 2 horas. Às 15h (metade do dia) o esperado é 1,2 L.
        var lembrete = RegrasLembretes.Agua(Situacao(aguaHoje: 500));
        Assert.NotNull(lembrete);
        Assert.Equal(3, lembrete.Janela);
        Assert.Equal("Você bebeu 500 ml de 2,4 L hoje. Que tal um copo agora?", lembrete.Corpo);
    }

    [Theory]
    [InlineData("10:30", 0)]   // antes da primeira conferência (início + 2 h)
    [InlineData("08:00", 0)]   // antes do início
    [InlineData("21:30", 0)]   // depois do fim
    [InlineData("15:00", 1000)] // 1 L de 1,2 L esperado: dentro da folga de um copo
    [InlineData("15:00", 2400)] // meta batida
    public void Agua_fica_quieta(string hora, int aguaHoje)
    {
        Assert.Null(RegrasLembretes.Agua(Situacao(hora, aguaHoje)));
    }

    [Fact]
    public void Agua_desligada_nao_avisa()
    {
        Assert.Null(RegrasLembretes.Agua(Situacao(preferencias: new PreferenciasLembretes { UsuarioId = "x", Agua = false })));
    }

    [Fact]
    public void Agua_cada_janela_tem_numero_proprio()
    {
        Assert.Equal(1, RegrasLembretes.Agua(Situacao("11:00"))!.Janela);
        Assert.Equal(1, RegrasLembretes.Agua(Situacao("12:59"))!.Janela);
        Assert.Equal(6, RegrasLembretes.Agua(Situacao("21:00"))!.Janela);
    }

    [Fact]
    public void Treino_lembra_no_horario_quando_falta_treino()
    {
        var lembrete = RegrasLembretes.Treino(Situacao("18:30"));
        Assert.NotNull(lembrete);
        Assert.Equal("Faltam 3 treinos para a meta da semana. Que tal hoje?", lembrete.Corpo);
        Assert.Equal("/treino", lembrete.Url);
    }

    [Theory]
    [InlineData("17:59")] // antes do horário
    [InlineData("21:00")] // passou a janela de 3 h
    public void Treino_so_dentro_da_janela(string hora)
    {
        Assert.Null(RegrasLembretes.Treino(Situacao(hora)));
    }

    [Fact]
    public void Treino_respeita_o_descanso_depois_de_um_dia_de_treino()
    {
        // Quarta, 1 de 4 feitos, treinou ontem: ainda dá (quinta a domingo = 4 dias para 3 treinos).
        Assert.Null(RegrasLembretes.Treino(Situacao("18:30", treinouOntem: true)));
    }

    [Fact]
    public void Treino_lembra_mesmo_depois_de_treinar_se_hoje_for_necessario()
    {
        // Sexta, 2 de 5 feitos: faltam 3 e restam 3 dias.
        var lembrete = RegrasLembretes.Treino(Situacao("18:30", treinosPorSemana: 5, treinosNaSemana: 2, treinouOntem: true, dia: new DateOnly(2026, 12, 4)));
        Assert.Equal("Faltam 3 treinos e restam 3 dias na semana: hoje é dia de treinar.", lembrete!.Corpo);
    }

    [Fact]
    public void Treino_no_domingo_com_um_faltando()
    {
        var lembrete = RegrasLembretes.Treino(Situacao("18:30", treinosPorSemana: 3, treinosNaSemana: 2, dia: new DateOnly(2026, 12, 6)));
        Assert.Equal("Falta 1 treino e resta 1 dia na semana: hoje é dia de treinar.", lembrete!.Corpo);
    }

    [Fact]
    public void Treino_com_meta_impossivel_ainda_incentiva()
    {
        var lembrete = RegrasLembretes.Treino(Situacao("18:30", treinosPorSemana: 5, treinosNaSemana: 0, dia: new DateOnly(2026, 12, 5)));
        Assert.Equal("A meta da semana não fecha mais, mas cada treino conta. Bora hoje?", lembrete!.Corpo);
    }

    [Theory]
    [InlineData(4, 4, false, true)]  // meta batida
    [InlineData(4, 1, true, true)]   // já treinou hoje
    [InlineData(null, 0, false, true)] // sem plano de treino
    [InlineData(4, 1, false, false)] // lembrete de treino desligado
    public void Treino_fica_quieto(int? porSemana, int feitos, bool treinouHoje, bool ligado)
    {
        var preferencias = new PreferenciasLembretes { UsuarioId = "x", Treino = ligado };
        Assert.Null(RegrasLembretes.Treino(Situacao("18:30", treinosPorSemana: porSemana, treinosNaSemana: feitos,
            treinouHoje: treinouHoje, preferencias: preferencias)));
    }

    [Fact]
    public void Checkin_no_dia_escolhido_quando_pendente()
    {
        var domingo = new DateOnly(2026, 12, 6);
        var lembrete = RegrasLembretes.Checkin(Situacao("10:15", dia: domingo, ultimoCheckin: domingo.AddDays(-7)));
        Assert.NotNull(lembrete);
        Assert.Equal("/checkin", lembrete.Url);

        var primeiro = RegrasLembretes.Checkin(Situacao("10:15", dia: domingo));
        Assert.StartsWith("Registre o primeiro check-in", primeiro!.Corpo);
    }

    [Fact]
    public void Checkin_fica_quieto()
    {
        var domingo = new DateOnly(2026, 12, 6);
        Assert.Null(RegrasLembretes.Checkin(Situacao("10:15", dia: domingo, ultimoCheckin: domingo.AddDays(-3)))); // feito na semana
        Assert.Null(RegrasLembretes.Checkin(Situacao("10:15", dia: domingo.AddDays(-1))));                         // não é o dia
        Assert.Null(RegrasLembretes.Checkin(Situacao("09:59", dia: domingo)));                                     // antes do horário
        Assert.Null(RegrasLembretes.Checkin(Situacao("10:15", dia: domingo, temPerfil: false)));                   // sem perfil
    }
}

/// <summary>Relógio que os testes podem adiantar.</summary>
public sealed class RelogioAjustavel(DateTimeOffset agora) : TimeProvider
{
    public DateTimeOffset Agora { get; set; } = agora;

    public override DateTimeOffset GetUtcNow() => Agora;
}

/// <summary>Serviço de push falso: guarda o que recebeu. Endereços com "expirada" respondem 410; com "quebrada", 500.</summary>
public sealed class ServicoPushFalso : HttpMessageHandler
{
    public ConcurrentQueue<PushRecebido> Recebidos { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken ct)
    {
        // Copia tudo na hora: quem manda descarta o pedido depois.
        Recebidos.Enqueue(new PushRecebido(
            pedido.RequestUri!,
            string.Join(",", pedido.Content!.Headers.ContentEncoding),
            pedido.Headers.GetValues("TTL").Single(),
            pedido.Headers.GetValues("Topic").Single(),
            pedido.Headers.Authorization!.Scheme,
            pedido.Headers.Authorization.Parameter!,
            await pedido.Content.ReadAsByteArrayAsync(ct)));
        var url = pedido.RequestUri!.ToString();
        return new HttpResponseMessage(url.Contains("expirada") ? HttpStatusCode.Gone
            : url.Contains("quebrada") ? HttpStatusCode.InternalServerError
            : HttpStatusCode.Created);
    }
}

public record PushRecebido(Uri Url, string ContentEncoding, string Ttl, string Topic, string Esquema, string Autorizacao, byte[] Corpo);

/// <summary>Um navegador de mentira: tem o par de chaves e decifra como o Chrome faria (RFC 8291, lado de quem recebe).</summary>
public sealed class NavegadorDeTeste
{
    private readonly ECDiffieHellman _chave = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);

    public byte[] ChavePublica => CriptografiaPush.ExportarChavePublica(_chave);

    public byte[] Auth { get; } = RandomNumberGenerator.GetBytes(16);

    public object Inscricao(string endpoint) =>
        new { endpoint, expirationTime = (object?)null, keys = new { p256dh = Base64Url.Codificar(ChavePublica), auth = Base64Url.Codificar(Auth) } };

    public byte[] Decifrar(byte[] corpo)
    {
        var salt = corpo[..16];
        Assert.Equal(4096u, BinaryPrimitives.ReadUInt32BigEndian(corpo.AsSpan(16)));
        var tamanhoChave = corpo[20];
        var publicaServidor = corpo[21..(21 + tamanhoChave)];
        var cifrado = corpo[(21 + tamanhoChave)..];

        using var servidor = CriptografiaPush.ImportarChavePublica(publicaServidor);
        var segredo = _chave.DeriveRawSecretAgreement(servidor.PublicKey);
        var info = CriptografiaPush.Concatenar("WebPush: info\0"u8.ToArray(), ChavePublica, publicaServidor);
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, segredo, 32, Auth, info);
        var prk = HKDF.Extract(HashAlgorithmName.SHA256, ikm, salt);
        var cek = HKDF.Expand(HashAlgorithmName.SHA256, prk, 16, "Content-Encoding: aes128gcm\0"u8.ToArray());
        var nonce = HKDF.Expand(HashAlgorithmName.SHA256, prk, 12, "Content-Encoding: nonce\0"u8.ToArray());

        var aberto = new byte[cifrado.Length - 16];
        using var aes = new AesGcm(cek, 16);
        aes.Decrypt(nonce, cifrado[..^16], cifrado[^16..], aberto);

        var fim = Array.FindLastIndex(aberto, b => b != 0);
        Assert.Equal(0x02, aberto[fim]); // delimitador do último registro
        return aberto[..fim];
    }
}

/// <summary>API com chaves VAPID, o serviço de push falso e o relógio parado numa quarta-feira, 15h em Brasília.</summary>
public class FabricaApiComPush : FabricaApi
{
    public static readonly (string Publica, string Privada) Chaves = Vapid.GerarChaves();

    public ServicoPushFalso Push { get; } = new();

    public RelogioAjustavel Relogio { get; } = new(new DateTimeOffset(2026, 12, 2, 15, 0, 0, TimeSpan.FromHours(-3)));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("WebPush:ChavePublica", Chaves.Publica);
        builder.UseSetting("WebPush:ChavePrivada", Chaves.Privada);
        builder.UseSetting("WebPush:Assunto", "mailto:contato@folego.invalid");
        builder.UseSetting("WebPush:HostsExtras:0", "push.exemplo.test");
        builder.ConfigureTestServices(servicos =>
        {
            servicos.AddSingleton<TimeProvider>(Relogio);
            servicos.AddHttpClient<ServicoPush>().ConfigurePrimaryHttpMessageHandler(() => Push);
        });
    }
}

public class NotificacoesSemChavesTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    [Fact]
    public async Task Sem_chaves_as_notificacoes_ficam_desligadas()
    {
        var c = await fabrica.CriarClienteLogadoAsync();

        var estado = await c.GetFromJsonAsync<JsonElement>("/api/notificacoes");
        Assert.False(estado.GetProperty("configurado").GetBoolean());
        Assert.Equal(JsonValueKind.Null, estado.GetProperty("chavePublica").ValueKind);

        var inscricao = new NavegadorDeTeste().Inscricao("https://fcm.googleapis.com/fcm/send/abc");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await c.PostAsJsonAsync("/api/notificacoes/inscricoes", inscricao)).StatusCode);
    }
}

public class NotificacoesTests(FabricaApiComPush fabrica) : IClassFixture<FabricaApiComPush>
{
    private static string Endpoint(string nome = "") => $"https://push.exemplo.test/{nome}{Guid.NewGuid():N}";

    private List<PushRecebido> RecebidosPara(string endpoint) =>
        fabrica.Push.Recebidos.Where(r => r.Url.ToString() == endpoint).ToList();

    private async Task<string> IdAsync(HttpClient c) =>
        (await c.GetFromJsonAsync<JsonElement>("/api/auth/eu")).GetProperty("id").GetString()!;

    [Fact]
    public async Task Estado_traz_a_chave_publica_e_as_preferencias_padrao()
    {
        var c = await fabrica.CriarClienteLogadoAsync();

        var estado = await c.GetFromJsonAsync<JsonElement>("/api/notificacoes");
        Assert.True(estado.GetProperty("configurado").GetBoolean());
        Assert.Equal(FabricaApiComPush.Chaves.Publica, estado.GetProperty("chavePublica").GetString());
        Assert.Equal(0, estado.GetProperty("aparelhos").GetInt32());
        var p = estado.GetProperty("preferencias");
        Assert.True(p.GetProperty("agua").GetBoolean());
        Assert.Equal("09:00:00", p.GetProperty("aguaInicio").GetString());
        Assert.Equal("Sunday", p.GetProperty("checkinDia").GetString());
    }

    [Fact]
    public async Task Inscrever_valida_o_endereco_e_as_chaves()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        var navegador = new NavegadorDeTeste();

        var forasteiro = await c.PostAsJsonAsync("/api/notificacoes/inscricoes", navegador.Inscricao("https://meu-servidor.exemplo.com/push"));
        Assert.Equal(HttpStatusCode.BadRequest, forasteiro.StatusCode);

        var semAuth = await c.PostAsJsonAsync("/api/notificacoes/inscricoes",
            new { endpoint = Endpoint(), keys = new { p256dh = Base64Url.Codificar(navegador.ChavePublica), auth = "curto" } });
        Assert.Equal(HttpStatusCode.BadRequest, semAuth.StatusCode);

        var chaveRuim = navegador.ChavePublica;
        chaveRuim[64] ^= 1;
        var foraDaCurva = await c.PostAsJsonAsync("/api/notificacoes/inscricoes",
            new { endpoint = Endpoint(), keys = new { p256dh = Base64Url.Codificar(chaveRuim), auth = Base64Url.Codificar(navegador.Auth) } });
        Assert.Equal(HttpStatusCode.BadRequest, foraDaCurva.StatusCode);
    }

    [Fact]
    public async Task Mesmo_aparelho_conta_uma_vez_e_muda_de_conta_junto_com_a_pessoa()
    {
        var ana = await fabrica.CriarClienteLogadoAsync();
        var bia = await fabrica.CriarClienteLogadoAsync();
        var inscricao = new NavegadorDeTeste().Inscricao(Endpoint());

        (await ana.PostAsJsonAsync("/api/notificacoes/inscricoes", inscricao)).EnsureSuccessStatusCode();
        var deNovo = await (await ana.PostAsJsonAsync("/api/notificacoes/inscricoes", inscricao)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, deNovo.GetProperty("aparelhos").GetInt32());

        // Saiu da conta da Ana e entrou com a da Bia no mesmo celular.
        (await bia.PostAsJsonAsync("/api/notificacoes/inscricoes", inscricao)).EnsureSuccessStatusCode();
        Assert.Equal(0, (await ana.GetFromJsonAsync<JsonElement>("/api/notificacoes")).GetProperty("aparelhos").GetInt32());
        Assert.Equal(1, (await bia.GetFromJsonAsync<JsonElement>("/api/notificacoes")).GetProperty("aparelhos").GetInt32());
    }

    [Fact]
    public async Task Teste_chega_cifrado_e_assinado_e_o_navegador_le()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        var navegador = new NavegadorDeTeste();
        var endpoint = Endpoint();
        (await c.PostAsJsonAsync("/api/notificacoes/inscricoes", navegador.Inscricao(endpoint))).EnsureSuccessStatusCode();

        var resposta = await (await c.PostAsync("/api/notificacoes/teste", null)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, resposta.GetProperty("enviadas").GetInt32());

        var recebido = Assert.Single(RecebidosPara(endpoint));
        Assert.Equal("aes128gcm", recebido.ContentEncoding);
        Assert.Equal("10800", recebido.Ttl);
        Assert.Equal("teste", recebido.Topic);
        Assert.Equal("vapid", recebido.Esquema);
        Assert.StartsWith("t=", recebido.Autorizacao);
        Assert.EndsWith($"k={FabricaApiComPush.Chaves.Publica}", recebido.Autorizacao);

        var mensagem = JsonDocument.Parse(navegador.Decifrar(recebido.Corpo)).RootElement;
        Assert.Equal("Fôlego", mensagem.GetProperty("titulo").GetString());
        Assert.Equal("As notificações estão funcionando neste aparelho.", mensagem.GetProperty("corpo").GetString());
        Assert.Equal("/", mensagem.GetProperty("url").GetString());
    }

    [Fact]
    public async Task Aparelho_que_saiu_do_servico_de_push_e_apagado()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        (await c.PostAsJsonAsync("/api/notificacoes/inscricoes", new NavegadorDeTeste().Inscricao(Endpoint("expirada-")))).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/notificacoes/inscricoes", new NavegadorDeTeste().Inscricao(Endpoint()))).EnsureSuccessStatusCode();

        var resposta = await (await c.PostAsync("/api/notificacoes/teste", null)).Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(1, resposta.GetProperty("enviadas").GetInt32());
        Assert.Equal(1, resposta.GetProperty("removidas").GetInt32());
        Assert.Equal(1, (await c.GetFromJsonAsync<JsonElement>("/api/notificacoes")).GetProperty("aparelhos").GetInt32());
    }

    [Fact]
    public async Task Erros_seguidos_removem_o_aparelho()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        (await c.PostAsJsonAsync("/api/notificacoes/inscricoes", new NavegadorDeTeste().Inscricao(Endpoint("quebrada-")))).EnsureSuccessStatusCode();

        for (var i = 1; i < ServicoLembretes.MaximoFalhasSeguidas; i++)
            Assert.Equal(1, (await (await c.PostAsync("/api/notificacoes/teste", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("falhas").GetInt32());
        Assert.Equal(1, (await c.GetFromJsonAsync<JsonElement>("/api/notificacoes")).GetProperty("aparelhos").GetInt32());

        var ultima = await (await c.PostAsync("/api/notificacoes/teste", null)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, ultima.GetProperty("removidas").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsync("/api/notificacoes/teste", null)).StatusCode); // sem aparelho
    }

    [Fact]
    public async Task Remover_para_de_mandar_para_o_aparelho()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        var endpoint = Endpoint();
        (await c.PostAsJsonAsync("/api/notificacoes/inscricoes", new NavegadorDeTeste().Inscricao(endpoint))).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.NoContent, (await c.PostAsJsonAsync("/api/notificacoes/inscricoes/remover", new { endpoint })).StatusCode);
        Assert.Equal(0, (await c.GetFromJsonAsync<JsonElement>("/api/notificacoes")).GetProperty("aparelhos").GetInt32());
    }

    [Fact]
    public async Task Preferencias_validam_e_ficam_guardadas()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        object Prefs(string inicio, string fim, int intervalo) => new
        {
            agua = true, aguaInicio = inicio, aguaFim = fim, aguaIntervaloHoras = intervalo,
            treino = false, treinoHorario = "06:30", checkin = true, checkinDia = "Monday", checkinHorario = "07:45:30",
        };

        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync("/api/notificacoes/preferencias", Prefs("08:00", "20:00", 5))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync("/api/notificacoes/preferencias", Prefs("20:00", "08:00", 2))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync("/api/notificacoes/preferencias", Prefs("08:00", "09:00", 2))).StatusCode);

        (await c.PutAsJsonAsync("/api/notificacoes/preferencias", Prefs("07:00", "22:00", 3))).EnsureSuccessStatusCode();
        var p = (await c.GetFromJsonAsync<JsonElement>("/api/notificacoes")).GetProperty("preferencias");
        Assert.Equal("07:00:00", p.GetProperty("aguaInicio").GetString());
        Assert.Equal(3, p.GetProperty("aguaIntervaloHoras").GetInt32());
        Assert.False(p.GetProperty("treino").GetBoolean());
        Assert.Equal("Monday", p.GetProperty("checkinDia").GetString());
        Assert.Equal("07:45:00", p.GetProperty("checkinHorario").GetString()); // minuto cheio
    }

    [Fact]
    public async Task Disparo_manda_o_lembrete_da_agua_uma_vez_por_janela()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        var navegador = new NavegadorDeTeste();
        var endpoint = Endpoint();
        (await c.PostAsJsonAsync("/api/notificacoes/inscricoes", navegador.Inscricao(endpoint))).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/habitos/agua", new { ml = 300 })).EnsureSuccessStatusCode();
        // Treino e check-in não entram: sem plano de treino e quarta não é o dia do check-in.

        await ProcessarAsync();
        await ProcessarAsync(); // o segundo disparo da mesma janela não repete

        var mensagem = JsonDocument.Parse(navegador.Decifrar(Assert.Single(RecebidosPara(endpoint)).Corpo)).RootElement;
        Assert.Equal("Hora de beber água", mensagem.GetProperty("titulo").GetString());
        Assert.StartsWith("Você bebeu 300 ml de 2 L hoje", mensagem.GetProperty("corpo").GetString());
        Assert.Equal("agua", mensagem.GetProperty("tag").GetString());

        using (var escopo = fabrica.Services.CreateScope())
        {
            var db = escopo.ServiceProvider.GetRequiredService<FolegoDbContext>();
            var id = await IdAsync(c);
            var enviado = Assert.Single(await db.LembretesEnviados.Where(l => l.UsuarioId == id).ToListAsync());
            Assert.Equal((TipoLembrete.Agua, 3), (enviado.Tipo, enviado.Janela)); // 15h com início às 9h, de 2 em 2 horas
        }

        // Duas horas depois, nova janela: avisa de novo (continua atrás).
        fabrica.Relogio.Agora = fabrica.Relogio.Agora.AddHours(2);
        try
        {
            await ProcessarAsync();
            Assert.Equal(2, RecebidosPara(endpoint).Count);
        }
        finally
        {
            fabrica.Relogio.Agora = fabrica.Relogio.Agora.AddHours(-2);
        }
    }

    [Fact]
    public async Task Disparo_nao_avisa_quem_esta_em_dia()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        var endpoint = Endpoint();
        (await c.PostAsJsonAsync("/api/notificacoes/inscricoes", new NavegadorDeTeste().Inscricao(endpoint))).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/habitos/agua", new { ml = 1200 })).EnsureSuccessStatusCode();

        await ProcessarAsync();

        Assert.Empty(RecebidosPara(endpoint));
    }

    [Fact]
    public async Task Exportar_inclui_as_notificacoes_sem_as_chaves()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        var navegador = new NavegadorDeTeste();
        (await c.PostAsJsonAsync("/api/notificacoes/inscricoes", navegador.Inscricao(Endpoint()))).EnsureSuccessStatusCode();

        var texto = await c.GetStringAsync("/api/conta/exportar");
        var notificacoes = JsonDocument.Parse(texto).RootElement.GetProperty("notificacoes");

        Assert.Equal("push.exemplo.test", Assert.Single(notificacoes.GetProperty("aparelhos").EnumerateArray()).GetProperty("servico").GetString());
        Assert.DoesNotContain(Base64Url.Codificar(navegador.Auth), texto);
    }

    private async Task ProcessarAsync()
    {
        using var escopo = fabrica.Services.CreateScope();
        await escopo.ServiceProvider.GetRequiredService<ServicoLembretes>().ProcessarAsync(CancellationToken.None);
    }
}
