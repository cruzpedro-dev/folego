using Folego.Api.Data;

namespace Folego.Api.Auth;

/// <summary>
/// Comando de terminal para criar convites (ainda não há tela de administrador):
///   dotnet run --project api/Folego.Api -- criar-convite [email] [dias]
/// </summary>
public static class ComandoCriarConvite
{
    public const string Nome = "criar-convite";

    public static async Task<int> ExecutarAsync(IServiceProvider servicos, string[] args)
    {
        var email = args.Length > 0 ? args[0] : null;
        var dias = 7;
        if (args.Length > 1 && (!int.TryParse(args[1], out dias) || dias is < 1 or > 90))
        {
            Console.Error.WriteLine("Dias deve ser um número de 1 a 90.");
            return 1;
        }

        using var escopo = servicos.CreateScope();
        var convites = escopo.ServiceProvider.GetRequiredService<ServicoConvites>();
        var codigo = await convites.CriarAsync(email, TimeSpan.FromDays(dias));

        Console.WriteLine();
        Console.WriteLine($"Convite criado: {codigo}");
        Console.WriteLine($"Vale por {dias} dia(s){(email is null ? " para qualquer e-mail" : $" só para {email}")}.");
        Console.WriteLine("Guarde o código agora: ele não fica salvo em lugar nenhum.");
        return 0;
    }
}
