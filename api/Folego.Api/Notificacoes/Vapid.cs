using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Folego.Api.Notificacoes;

/// <summary>
/// Identificação do servidor junto ao serviço de push (VAPID, RFC 8292): um JWT assinado com ES256.
/// O navegador guarda a chave pública na inscrição e o serviço de push só aceita mensagens assinadas por ela.
/// </summary>
public sealed class Vapid : IDisposable
{
    /// <summary>Validade do token (o máximo permitido é 24 h).</summary>
    public static readonly TimeSpan Validade = TimeSpan.FromHours(12);

    private readonly ECDsa _chave;

    /// <summary>Chave pública em base64url (vai para o navegador e no cabeçalho "k=").</summary>
    public string ChavePublica { get; }

    /// <summary>Contato do responsável pelo app ("mailto:" ou "https:"), exigido por alguns serviços.</summary>
    public string Assunto { get; }

    public Vapid(string chavePublica, string chavePrivada, string assunto)
    {
        var publica = Base64Url.Decodificar(chavePublica);
        var privada = Base64Url.Decodificar(chavePrivada);
        if (publica.Length != 65 || publica[0] != 0x04 || privada.Length != 32)
            throw new InvalidOperationException("Chaves VAPID inválidas: gere de novo com 'gerar-chaves-push'.");
        if (!assunto.StartsWith("mailto:", StringComparison.Ordinal) && !assunto.StartsWith("https://", StringComparison.Ordinal))
            throw new InvalidOperationException("WebPush:Assunto deve começar com 'mailto:' ou 'https://'.");

        _chave = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            D = privada,
            Q = new ECPoint { X = publica[1..33], Y = publica[33..65] },
        });
        ChavePublica = chavePublica;
        Assunto = assunto;
    }

    /// <summary>Cabeçalho Authorization para um envio: "vapid t=&lt;jwt&gt;, k=&lt;chave pública&gt;".</summary>
    public string Autorizacao(Uri endpoint, DateTimeOffset agora)
    {
        var cabecalho = Base64Url.Codificar("""{"typ":"JWT","alg":"ES256"}""");
        var corpo = Base64Url.Codificar(JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["aud"] = endpoint.GetLeftPart(UriPartial.Authority),
            ["exp"] = agora.Add(Validade).ToUnixTimeSeconds(),
            ["sub"] = Assunto,
        }));
        var assinado = $"{cabecalho}.{corpo}";
        // ES256 no JWT usa a assinatura "crua" R||S (64 bytes), que é o padrão do SignData no .NET.
        var assinatura = _chave.SignData(Encoding.ASCII.GetBytes(assinado), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return $"vapid t={assinado}.{Base64Url.Codificar(assinatura)}, k={ChavePublica}";
    }

    /// <summary>Gera um par novo (comando gerar-chaves-push). A privada nunca vai para o repositório.</summary>
    public static (string Publica, string Privada) GerarChaves()
    {
        using var chave = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = chave.ExportParameters(true);
        return (Base64Url.Codificar(CriptografiaPush.Concatenar([0x04], p.Q.X!, p.Q.Y!)), Base64Url.Codificar(p.D!));
    }

    public void Dispose() => _chave.Dispose();
}
