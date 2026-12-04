using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Data;

/// <summary>
/// Aplica as migrações pendentes e sai. Em produção roda como job antes de cada versão nova da API, então uma
/// migração que falha impede o deploy em vez de derrubar a API no meio do uso.
/// </summary>
public static class ComandoMigrar
{
    public const string Nome = "migrar";

    public static async Task<int> ExecutarAsync(IServiceProvider servicos)
    {
        using var escopo = servicos.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<FolegoDbContext>();

        var pendentes = (await db.Database.GetPendingMigrationsAsync()).ToList();
        if (pendentes.Count == 0)
        {
            Console.WriteLine("Banco em dia: nenhuma migração pendente.");
            return 0;
        }

        Console.WriteLine($"Aplicando {pendentes.Count} migração(ões): {string.Join(", ", pendentes)}");
        // O EF Core trava o banco durante a migração (__EFMigrationsLock): dois jobs ao mesmo tempo não se atrapalham.
        await db.Database.MigrateAsync();
        Console.WriteLine("Migrações aplicadas.");
        return 0;
    }
}
