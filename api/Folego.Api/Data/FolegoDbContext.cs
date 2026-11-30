using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Data;

/// <summary>
/// Banco de dados do Fôlego. As tabelas entram aqui a partir da etapa 3 da Fase 0
/// (login por convite com ASP.NET Identity).
/// </summary>
public class FolegoDbContext(DbContextOptions<FolegoDbContext> options) : DbContext(options)
{
}
