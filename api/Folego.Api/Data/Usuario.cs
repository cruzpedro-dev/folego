using Microsoft.AspNetCore.Identity;

namespace Folego.Api.Data;

/// <summary>Pessoa com conta no Fôlego. O login é o e-mail (UserName = Email).</summary>
public class Usuario : IdentityUser
{
    public required string Nome { get; set; }

    public DateTimeOffset CriadoEm { get; set; }
}
