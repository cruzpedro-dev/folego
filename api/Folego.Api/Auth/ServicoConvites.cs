using System.Security.Cryptography;
using System.Text;
using Folego.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Auth;

/// <summary>Cria convites e reserva um convite válido na hora do cadastro.</summary>
public class ServicoConvites(FolegoDbContext db, TimeProvider relogio)
{
    // Sem 0/O, 1/I/L: fácil de ler e digitar no celular.
    private const string Alfabeto = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    private const int TamanhoCodigo = 12;

    public static readonly TimeSpan ValidadePadrao = TimeSpan.FromDays(7);

    /// <summary>Cria um convite e devolve o código (é a única vez que ele aparece).</summary>
    public async Task<string> CriarAsync(string? email = null, TimeSpan? validade = null, CancellationToken ct = default)
    {
        var codigo = GerarCodigo();
        var agora = relogio.GetUtcNow();

        db.Convites.Add(new Convite
        {
            CodigoHash = Hash(codigo),
            Email = NormalizarEmail(email),
            CriadoEm = agora,
            ExpiraEm = agora + (validade ?? ValidadePadrao),
        });
        await db.SaveChangesAsync(ct);

        return codigo;
    }

    /// <summary>
    /// Marca como usado um convite válido para esse e-mail. Devolve false se o código não existe, já foi usado,
    /// expirou ou é de outro e-mail. A marcação é um UPDATE único, então dois cadastros ao mesmo tempo
    /// não conseguem usar o mesmo convite. Chamar dentro de uma transação, para desfazer se o cadastro falhar.
    /// </summary>
    public async Task<bool> ReservarAsync(string codigo, string email, CancellationToken ct = default)
    {
        var hash = Hash(codigo);
        var emailNormalizado = NormalizarEmail(email);
        var agora = relogio.GetUtcNow();

        var linhas = await db.Convites
            .Where(c => c.CodigoHash == hash
                && c.UsadoEm == null
                && c.ExpiraEm > agora
                && (c.Email == null || c.Email == emailNormalizado))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsadoEm, agora), ct);

        return linhas == 1;
    }

    /// <summary>Registra quem usou o convite (depois que a conta foi criada).</summary>
    public Task VincularUsuarioAsync(string codigo, string usuarioId, CancellationToken ct = default)
    {
        var hash = Hash(codigo);
        return db.Convites
            .Where(c => c.CodigoHash == hash)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsadoPorId, usuarioId), ct);
    }

    /// <summary>Código no formato XXXX-XXXX-XXXX.</summary>
    public static string GerarCodigo()
    {
        var bruto = RandomNumberGenerator.GetString(Alfabeto, TamanhoCodigo);
        return string.Join('-', bruto.Chunk(4).Select(parte => new string(parte)));
    }

    /// <summary>Aceita o código com ou sem traços, espaços e em minúsculas.</summary>
    public static string NormalizarCodigo(string codigo) =>
        new(codigo.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    public static string Hash(string codigo) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(NormalizarCodigo(codigo))));

    private static string? NormalizarEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
}
