using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace Folego.Api.Notificacoes;

/// <summary>
/// Cifra a mensagem para o navegador (RFC 8291, "aes128gcm"). O serviço de push (Google, Mozilla, Apple) só
/// repassa os bytes: quem lê é o navegador, com a chave que ele mesmo gerou na inscrição.
/// Feito com o que já vem no .NET (ECDH P-256, HKDF-SHA256, AES-128-GCM), sem biblioteca de terceiros.
/// </summary>
public static class CriptografiaPush
{
    /// <summary>Tamanho do registro anunciado no cabeçalho (a mensagem inteira cabe num registro só).</summary>
    private const int TamanhoRegistro = 4096;

    /// <summary>Os serviços de push aceitam até 4096 bytes no corpo; tirando cabeçalho, tag e delimitador sobra isto.</summary>
    public const int TamanhoMaximoTexto = TamanhoRegistro - 86 - 16 - 1;

    private static readonly byte[] InfoChave = "WebPush: info\0"u8.ToArray();
    private static readonly byte[] InfoCek = "Content-Encoding: aes128gcm\0"u8.ToArray();
    private static readonly byte[] InfoNonce = "Content-Encoding: nonce\0"u8.ToArray();

    /// <param name="texto">O conteúdo (JSON da notificação).</param>
    /// <param name="chaveNavegador">Chave pública do navegador (p256dh, 65 bytes, ponto não comprimido).</param>
    /// <param name="segredoAuth">Segredo de autenticação do navegador (auth, 16 bytes).</param>
    /// <param name="remetente">Par de chaves do servidor; só os testes passam um fixo (o normal é um novo por mensagem).</param>
    /// <param name="salt">16 bytes aleatórios; só os testes passam um fixo.</param>
    public static byte[] Criptografar(
        ReadOnlySpan<byte> texto, byte[] chaveNavegador, byte[] segredoAuth, ECDiffieHellman? remetente = null, byte[]? salt = null)
    {
        if (texto.Length > TamanhoMaximoTexto)
            throw new ArgumentException($"A mensagem passa de {TamanhoMaximoTexto} bytes.", nameof(texto));
        if (segredoAuth.Length != 16)
            throw new ArgumentException("O segredo auth deve ter 16 bytes.", nameof(segredoAuth));

        salt ??= RandomNumberGenerator.GetBytes(16);
        using var chaveTemporaria = remetente is null ? ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256) : null;
        var servidor = remetente ?? chaveTemporaria!;

        using var navegador = ImportarChavePublica(chaveNavegador);
        var publicaServidor = ExportarChavePublica(servidor);

        // 1) Segredo compartilhado (ECDH) misturado com o auth do navegador.
        var segredoEcdh = servidor.DeriveRawSecretAgreement(navegador.PublicKey);
        var infoChave = Concatenar(InfoChave, chaveNavegador, publicaServidor);
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, segredoEcdh, 32, segredoAuth, infoChave);

        // 2) Chave do conteúdo e nonce, a partir do salt.
        var prk = HKDF.Extract(HashAlgorithmName.SHA256, ikm, salt);
        var cek = HKDF.Expand(HashAlgorithmName.SHA256, prk, 16, InfoCek);
        var nonce = HKDF.Expand(HashAlgorithmName.SHA256, prk, 12, InfoNonce);

        // 3) Texto + delimitador 0x02 (último registro), cifrado com AES-128-GCM.
        var aberto = new byte[texto.Length + 1];
        texto.CopyTo(aberto);
        aberto[^1] = 0x02;

        var cabecalho = new byte[16 + 4 + 1 + publicaServidor.Length];
        salt.CopyTo(cabecalho, 0);
        BinaryPrimitives.WriteUInt32BigEndian(cabecalho.AsSpan(16), TamanhoRegistro);
        cabecalho[20] = (byte)publicaServidor.Length;
        publicaServidor.CopyTo(cabecalho, 21);

        var corpo = new byte[cabecalho.Length + aberto.Length + 16];
        cabecalho.CopyTo(corpo, 0);
        using var aes = new AesGcm(cek, 16);
        aes.Encrypt(nonce, aberto, corpo.AsSpan(cabecalho.Length, aberto.Length), corpo.AsSpan(cabecalho.Length + aberto.Length, 16));
        return corpo;
    }

    /// <summary>Lê uma chave pública P-256 no formato do navegador (0x04 + X + Y). Recusa ponto fora da curva.</summary>
    public static ECDiffieHellman ImportarChavePublica(byte[] chave)
    {
        if (chave.Length != 65 || chave[0] != 0x04 || !NaCurva(chave.AsSpan(1, 32), chave.AsSpan(33, 32)))
            throw new CryptographicException("Chave pública P-256 inválida.");

        return ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = chave[1..33], Y = chave[33..65] },
        });
    }

    // Curva P-256 (FIPS 186-4): y² = x³ − 3x + b (mod p).
    private static readonly BigInteger P = BigInteger.Parse("0FFFFFFFF00000001000000000000000000000000FFFFFFFFFFFFFFFFFFFFFFFF", NumberStyles.HexNumber);
    private static readonly BigInteger B = BigInteger.Parse("05AC635D8AA3A93E7B3EBBD55769886BC651D06B0CC53B0F63BCE3C3E27D2604B", NumberStyles.HexNumber);

    /// <summary>
    /// Confere se o ponto está na curva. O .NET recusa ponto inválido com exceções diferentes no Windows e no Linux;
    /// a conta direta dá a mesma resposta em qualquer sistema (e evita ataque com ponto inválido no ECDH).
    /// </summary>
    private static bool NaCurva(ReadOnlySpan<byte> xBytes, ReadOnlySpan<byte> yBytes)
    {
        var x = new BigInteger(xBytes, isUnsigned: true, isBigEndian: true);
        var y = new BigInteger(yBytes, isUnsigned: true, isBigEndian: true);
        if (x >= P || y >= P) return false;
        var direita = (BigInteger.ModPow(x, 3, P) - 3 * x + B) % P;
        if (direita < 0) direita += P;
        return BigInteger.ModPow(y, 2, P) == direita;
    }

    public static byte[] ExportarChavePublica(ECDiffieHellman chave)
    {
        var q = chave.ExportParameters(false).Q;
        return Concatenar([0x04], q.X!, q.Y!);
    }

    public static byte[] Concatenar(params byte[][] partes)
    {
        var resultado = new byte[partes.Sum(p => p.Length)];
        var posicao = 0;
        foreach (var parte in partes)
        {
            parte.CopyTo(resultado, posicao);
            posicao += parte.Length;
        }
        return resultado;
    }
}

/// <summary>Base64 "url-safe" sem "=" no fim, como o navegador entrega as chaves (RFC 4648 §5).</summary>
public static class Base64Url
{
    public static string Codificar(ReadOnlySpan<byte> bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static byte[] Decodificar(string texto)
    {
        var s = texto.Trim().Replace('-', '+').Replace('_', '/');
        s += (s.Length % 4) switch { 2 => "==", 3 => "=", 0 => "", _ => throw new FormatException("Base64url inválido.") };
        return Convert.FromBase64String(s);
    }

    /// <summary>Decodifica sem lançar exceção; null se o texto não for base64url válido.</summary>
    public static byte[]? TentarDecodificar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        try { return Decodificar(texto); }
        catch (FormatException) { return null; }
    }

    public static string Codificar(string texto) => Codificar(Encoding.UTF8.GetBytes(texto));
}
