using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Folego.Api.Notificacoes;

/// <summary>
/// Configuração do push, lida uma vez: chaves VAPID (variáveis secretas, nunca no código) e os serviços de push
/// aceitos. Sem chaves, as notificações ficam desligadas e o resto do app funciona normal.
/// </summary>
public sealed class ConfiguracaoPush : IDisposable
{
    /// <summary>
    /// Só manda para os serviços de push dos navegadores. O endereço vem do aparelho: sem esta lista, alguém poderia
    /// cadastrar um endereço qualquer e usar o servidor para fazer pedidos a outros sites (SSRF).
    /// </summary>
    public static readonly string[] HostsPadrao =
    [
        "fcm.googleapis.com",               // Chrome, Android, Opera, Samsung Internet
        "updates.push.services.mozilla.com", // Firefox
        "web.push.apple.com",               // Safari (iPhone com o app instalado na tela de início, Mac)
        "notify.windows.com",               // Edge
    ];

    public Vapid? Vapid { get; }

    public IReadOnlyList<string> HostsPermitidos { get; }

    public bool Configurado => Vapid is not null;

    public ConfiguracaoPush(IConfiguration config)
    {
        var secao = config.GetSection("WebPush");
        var publica = secao["ChavePublica"];
        var privada = secao["ChavePrivada"];
        if (!string.IsNullOrWhiteSpace(publica) && !string.IsNullOrWhiteSpace(privada))
            Vapid = new Vapid(publica, privada, secao["Assunto"] ?? "https://github.com/cruzpedro-dev/folego");

        HostsPermitidos = [.. HostsPadrao, .. secao.GetSection("HostsExtras").Get<string[]>() ?? []];
    }

    /// <summary>O endereço é HTTPS e de um serviço de push conhecido (o próprio host ou um subdomínio dele)?</summary>
    public bool EnderecoPermitido(string? endpoint) =>
        Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.IsDefaultPort
        && string.IsNullOrEmpty(uri.UserInfo)
        && HostsPermitidos.Any(h => uri.Host.Equals(h, StringComparison.OrdinalIgnoreCase)
                                    || uri.Host.EndsWith("." + h, StringComparison.OrdinalIgnoreCase));

    public void Dispose() => Vapid?.Dispose();
}

/// <summary>Conteúdo da notificação. O service worker do PWA lê estes campos e mostra na tela.</summary>
public record MensagemPush(string Titulo, string Corpo, string Url, string Tag);

public enum ResultadoEnvio
{
    Enviado,

    /// <summary>O aparelho cancelou a inscrição ou ela venceu (404/410): apagar.</summary>
    Expirada,

    Falhou,
}

/// <summary>Manda uma mensagem para um aparelho: corpo cifrado (RFC 8291) + assinatura VAPID (RFC 8292).</summary>
public sealed class ServicoPush(HttpClient http, ConfiguracaoPush config, TimeProvider relogio, ILogger<ServicoPush> log)
{
    /// <summary>Se o aparelho estiver desligado, o serviço de push guarda a mensagem por este tempo (depois perde o sentido).</summary>
    public static readonly TimeSpan ValidadePadrao = TimeSpan.FromHours(3);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ResultadoEnvio> EnviarAsync(InscricaoPush inscricao, MensagemPush mensagem, CancellationToken ct)
    {
        var vapid = config.Vapid ?? throw new InvalidOperationException("Push sem chaves VAPID.");
        if (!config.EnderecoPermitido(inscricao.Endpoint))
            return ResultadoEnvio.Expirada;

        var endpoint = new Uri(inscricao.Endpoint);
        var corpo = CriptografiaPush.Criptografar(
            JsonSerializer.SerializeToUtf8Bytes(mensagem, Json),
            Base64Url.Decodificar(inscricao.P256dh),
            Base64Url.Decodificar(inscricao.Auth));

        using var pedido = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new ByteArrayContent(corpo) };
        pedido.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        pedido.Content.Headers.ContentEncoding.Add("aes128gcm");
        pedido.Headers.Authorization = AuthenticationHeaderValue.Parse(vapid.Autorizacao(endpoint, relogio.GetUtcNow()));
        pedido.Headers.Add("TTL", ((int)ValidadePadrao.TotalSeconds).ToString());
        pedido.Headers.Add("Urgency", "normal");
        // Mensagem nova do mesmo tipo substitui a antiga que ainda não foi entregue (aparelho desligado).
        pedido.Headers.Add("Topic", mensagem.Tag);

        try
        {
            using var resposta = await http.SendAsync(pedido, ct);
            if (resposta.IsSuccessStatusCode) return ResultadoEnvio.Enviado;
            if (resposta.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone) return ResultadoEnvio.Expirada;

            var detalhe = await resposta.Content.ReadAsStringAsync(ct);
            log.LogWarning("Push recusado por {Host}: {Status} {Detalhe}", endpoint.Host, (int)resposta.StatusCode,
                detalhe.Length > 300 ? detalhe[..300] : detalhe);
            return ResultadoEnvio.Falhou;
        }
        catch (Exception e) when (e is HttpRequestException || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            log.LogWarning(e, "Push para {Host} não chegou ao serviço.", endpoint.Host);
            return ResultadoEnvio.Falhou;
        }
    }
}
