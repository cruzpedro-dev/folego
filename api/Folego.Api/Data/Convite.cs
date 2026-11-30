namespace Folego.Api.Data;

/// <summary>
/// Convite de uso único para criar uma conta. O código em si nunca é salvo:
/// só o hash (SHA-256), como uma senha.
/// </summary>
public class Convite
{
    public int Id { get; set; }

    /// <summary>SHA-256 do código normalizado, em hexadecimal (64 caracteres).</summary>
    public required string CodigoHash { get; set; }

    /// <summary>Se preenchido, só esse e-mail (em minúsculas) pode usar o convite.</summary>
    public string? Email { get; set; }

    public DateTimeOffset CriadoEm { get; set; }

    public DateTimeOffset ExpiraEm { get; set; }

    public DateTimeOffset? UsadoEm { get; set; }

    public string? UsadoPorId { get; set; }

    public Usuario? UsadoPor { get; set; }
}
