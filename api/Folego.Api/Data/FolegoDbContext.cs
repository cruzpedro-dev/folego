using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Data;

/// <summary>Banco de dados do Fôlego: tabelas do ASP.NET Identity (contas) + tabelas do app.</summary>
public class FolegoDbContext(DbContextOptions<FolegoDbContext> options) : IdentityDbContext<Usuario>(options)
{
    public DbSet<Convite> Convites => Set<Convite>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Usuario>(usuario =>
        {
            usuario.Property(u => u.Nome).HasMaxLength(100);
        });

        builder.Entity<Convite>(convite =>
        {
            convite.Property(c => c.CodigoHash).HasMaxLength(64).IsFixedLength();
            convite.HasIndex(c => c.CodigoHash).IsUnique();
            convite.Property(c => c.Email).HasMaxLength(256);
            convite.HasOne(c => c.UsadoPor)
                .WithMany()
                .HasForeignKey(c => c.UsadoPorId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
