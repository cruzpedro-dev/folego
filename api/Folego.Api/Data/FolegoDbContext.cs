using Folego.Api.Economia;
using Folego.Api.Engajamento;
using Folego.Api.Exames;
using Folego.Api.Habitos;
using Folego.Api.Notificacoes;
using Folego.Api.Nutricao;
using Folego.Api.Perfis;
using Folego.Api.Treinos;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Data;

/// <summary>Banco de dados do Fôlego: tabelas do ASP.NET Identity (contas) + tabelas do app.</summary>
public class FolegoDbContext(DbContextOptions<FolegoDbContext> options) : IdentityDbContext<Usuario>(options), IDataProtectionKeyContext
{
    /// <summary>
    /// Chaves que assinam os tokens de login. Ficam no banco porque o contêiner é recriado (e desliga sem uso):
    /// no disco dele, cada reinício deslogaria todo mundo.
    /// </summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public DbSet<Convite> Convites => Set<Convite>();

    public DbSet<Perfil> Perfis => Set<Perfil>();

    public DbSet<CheckinSemanal> Checkins => Set<CheckinSemanal>();

    public DbSet<AjustePlano> AjustesPlano => Set<AjustePlano>();

    public DbSet<PlanoTreino> PlanosTreino => Set<PlanoTreino>();

    public DbSet<FichaTreino> FichasTreino => Set<FichaTreino>();

    public DbSet<ItemFicha> ItensFicha => Set<ItemFicha>();

    public DbSet<SessaoTreino> SessoesTreino => Set<SessaoTreino>();

    public DbSet<SerieRegistrada> SeriesRegistradas => Set<SerieRegistrada>();

    public DbSet<RegistroDiario> RegistrosDiarios => Set<RegistroDiario>();

    public DbSet<RegistroAlimento> RegistrosAlimentos => Set<RegistroAlimento>();

    public DbSet<RefeicaoFavorita> RefeicoesFavoritas => Set<RefeicaoFavorita>();

    public DbSet<ItemFavorita> ItensFavorita => Set<ItemFavorita>();

    public DbSet<ConfiguracaoEconomia> ConfiguracoesEconomia => Set<ConfiguracaoEconomia>();

    public DbSet<GastoSuplemento> GastosSuplementos => Set<GastoSuplemento>();

    public DbSet<ConquistaUsuario> Conquistas => Set<ConquistaUsuario>();

    public DbSet<Parceria> Parcerias => Set<Parceria>();

    public DbSet<ConviteParceria> ConvitesParceria => Set<ConviteParceria>();

    public DbSet<Desafio> Desafios => Set<Desafio>();

    public DbSet<Exame> Exames => Set<Exame>();

    public DbSet<ResultadoExame> ResultadosExames => Set<ResultadoExame>();

    public DbSet<InscricaoPush> InscricoesPush => Set<InscricaoPush>();

    public DbSet<PreferenciasLembretes> PreferenciasLembretes => Set<PreferenciasLembretes>();

    public DbSet<LembreteEnviado> LembretesEnviados => Set<LembreteEnviado>();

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

        builder.Entity<Perfil>(perfil =>
        {
            perfil.HasKey(p => p.UsuarioId);
            perfil.HasOne(p => p.Usuario)
                .WithOne()
                .HasForeignKey<Perfil>(p => p.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade);

            perfil.Property(p => p.PesoKg).HasPrecision(5, 1);
            perfil.Property(p => p.PesoMetaKg).HasPrecision(5, 1);
            perfil.Property(p => p.Sexo).HasConversion<string>().HasMaxLength(20);
            perfil.Property(p => p.NivelAtividade).HasConversion<string>().HasMaxLength(20);
            perfil.Property(p => p.Objetivo).HasConversion<string>().HasMaxLength(20);
            perfil.Property(p => p.Alergias).HasMaxLength(500);
        });

        builder.Entity<CheckinSemanal>(checkin =>
        {
            checkin.HasIndex(c => new { c.UsuarioId, c.Data }).IsUnique();
            checkin.HasOne(c => c.Usuario).WithMany().HasForeignKey(c => c.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            checkin.Property(c => c.PesoKg).HasPrecision(5, 1);
            checkin.Property(c => c.CinturaCm).HasPrecision(5, 1);
            checkin.Property(c => c.Observacao).HasMaxLength(300);
        });

        builder.Entity<AjustePlano>(ajuste =>
        {
            ajuste.HasIndex(a => new { a.UsuarioId, a.Data });
            ajuste.HasOne(a => a.Usuario).WithMany().HasForeignKey(a => a.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            ajuste.Property(a => a.Motivo).HasMaxLength(300);
        });

        // --- Treino ---

        builder.Entity<PlanoTreino>(plano =>
        {
            plano.HasIndex(p => p.UsuarioId).IsUnique();
            plano.HasOne(p => p.Usuario).WithMany().HasForeignKey(p => p.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            plano.Property(p => p.Nome).HasMaxLength(100);
            plano.Property(p => p.Descricao).HasMaxLength(300);
            plano.HasMany(p => p.Fichas).WithOne(f => f.PlanoTreino).HasForeignKey(f => f.PlanoTreinoId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<FichaTreino>(ficha =>
        {
            ficha.Property(f => f.Letra).HasMaxLength(2);
            ficha.Property(f => f.Nome).HasMaxLength(100);
            ficha.HasMany(f => f.Itens).WithOne(i => i.FichaTreino).HasForeignKey(i => i.FichaTreinoId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ItemFicha>(item => item.Property(i => i.ExercicioSlug).HasMaxLength(60));

        builder.Entity<SessaoTreino>(sessao =>
        {
            sessao.HasOne(s => s.Usuario).WithMany().HasForeignKey(s => s.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            // Sem cascata aqui (o SQL Server não aceita dois caminhos de cascata até a sessão):
            // ao gerar um treino novo, o app zera FichaTreinoId das sessões antes de apagar o treino antigo.
            sessao.HasOne(s => s.FichaTreino).WithMany().HasForeignKey(s => s.FichaTreinoId)
                .OnDelete(DeleteBehavior.ClientSetNull);
            sessao.HasIndex(s => new { s.UsuarioId, s.IniciadaEm });
            sessao.Property(s => s.LetraFicha).HasMaxLength(2);
            sessao.Property(s => s.NomeFicha).HasMaxLength(100);
            sessao.HasMany(s => s.Series).WithOne(r => r.SessaoTreino).HasForeignKey(r => r.SessaoTreinoId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SerieRegistrada>(serie =>
        {
            serie.Property(s => s.ExercicioSlug).HasMaxLength(60);
            serie.Property(s => s.CargaKg).HasPrecision(6, 2);
            serie.HasIndex(s => new { s.SessaoTreinoId, s.ExercicioSlug });
        });

        // --- Hábitos ---

        builder.Entity<RegistroDiario>(registro =>
        {
            registro.HasIndex(r => new { r.UsuarioId, r.Data }).IsUnique();
            registro.HasOne(r => r.Usuario).WithMany().HasForeignKey(r => r.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            registro.Property(r => r.SonoHoras).HasPrecision(4, 1);
        });

        // --- Nutrição ---

        builder.Entity<RegistroAlimento>(registro =>
        {
            registro.HasIndex(r => new { r.UsuarioId, r.Data });
            registro.HasOne(r => r.Usuario).WithMany().HasForeignKey(r => r.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            registro.Property(r => r.Refeicao).HasConversion<string>().HasMaxLength(20);
            registro.Property(r => r.Gramas).HasPrecision(6, 1);
        });

        builder.Entity<RefeicaoFavorita>(favorita =>
        {
            favorita.HasOne(f => f.Usuario).WithMany().HasForeignKey(f => f.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            favorita.Property(f => f.Nome).HasMaxLength(60);
            favorita.HasMany(f => f.Itens).WithOne(i => i.RefeicaoFavorita).HasForeignKey(i => i.RefeicaoFavoritaId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ItemFavorita>(item => item.Property(i => i.Gramas).HasPrecision(6, 1));

        // --- Economia ---

        builder.Entity<ConfiguracaoEconomia>(config =>
        {
            config.HasKey(c => c.UsuarioId);
            config.HasOne(c => c.Usuario).WithOne().HasForeignKey<ConfiguracaoEconomia>(c => c.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            config.Property(c => c.MensalidadeAcademia).HasPrecision(10, 2);
            config.Property(c => c.PrecoDelivery).HasPrecision(10, 2);
            config.Property(c => c.CustoRefeicaoCasa).HasPrecision(10, 2);
        });

        // --- Exames ---

        builder.Entity<Exame>(e =>
        {
            e.HasIndex(x => new { x.UsuarioId, x.Data });
            e.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Laboratorio).HasMaxLength(100);
            e.Property(x => x.Observacao).HasMaxLength(500);
            e.HasMany(x => x.Resultados).WithOne(r => r.Exame).HasForeignKey(r => r.ExameId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ResultadoExame>(r =>
        {
            r.Property(x => x.Marcador).HasMaxLength(40);
            r.Property(x => x.Unidade).HasMaxLength(20);
            r.Property(x => x.Valor).HasPrecision(12, 3);
            r.Property(x => x.ReferenciaMin).HasPrecision(12, 3);
            r.Property(x => x.ReferenciaMax).HasPrecision(12, 3);
        });

        // --- Gamificação e modo casal ---

        builder.Entity<ConquistaUsuario>(c =>
        {
            c.HasIndex(x => new { x.UsuarioId, x.Codigo }).IsUnique();
            c.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            c.Property(x => x.Codigo).HasMaxLength(40);
        });

        builder.Entity<Parceria>(p =>
        {
            // Duas ligações com a mesma tabela de usuários: o SQL Server não aceita cascata nas duas.
            // Apagar a conta remove a dupla antes (ver ContaEndpoints).
            p.HasOne(x => x.UsuarioA).WithMany().HasForeignKey(x => x.UsuarioAId).OnDelete(DeleteBehavior.NoAction);
            p.HasOne(x => x.UsuarioB).WithMany().HasForeignKey(x => x.UsuarioBId).OnDelete(DeleteBehavior.NoAction);
            p.HasIndex(x => x.UsuarioAId).IsUnique();
            p.HasIndex(x => x.UsuarioBId).IsUnique();
            p.HasMany(x => x.Desafios).WithOne(d => d.Parceria).HasForeignKey(d => d.ParceriaId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ConviteParceria>(c =>
        {
            c.HasIndex(x => x.Codigo).IsUnique();
            c.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            c.Property(x => x.Codigo).HasMaxLength(12);
        });

        builder.Entity<Desafio>(d =>
        {
            d.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
            d.Property(x => x.Modo).HasConversion<string>().HasMaxLength(20);
            d.Property(x => x.CriadoPorId).HasMaxLength(450);
        });

        builder.Entity<GastoSuplemento>(gasto =>
        {
            gasto.HasIndex(g => new { g.UsuarioId, g.Data });
            gasto.HasOne(g => g.Usuario).WithMany().HasForeignKey(g => g.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            gasto.Property(g => g.Descricao).HasMaxLength(80);
            gasto.Property(g => g.Valor).HasPrecision(10, 2);
        });

        builder.Entity<InscricaoPush>(i =>
        {
            i.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            i.Property(x => x.Endpoint).HasMaxLength(800);
            i.HasIndex(x => x.Endpoint).IsUnique();
            i.Property(x => x.P256dh).HasMaxLength(100);
            i.Property(x => x.Auth).HasMaxLength(50);
        });

        builder.Entity<PreferenciasLembretes>(p =>
        {
            p.HasKey(x => x.UsuarioId);
            p.HasOne(x => x.Usuario).WithOne().HasForeignKey<PreferenciasLembretes>(x => x.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            p.Property(x => x.CheckinDia).HasConversion<string>().HasMaxLength(10);
        });

        builder.Entity<LembreteEnviado>(l =>
        {
            l.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            l.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(10);
            l.HasIndex(x => new { x.UsuarioId, x.Tipo, x.Data, x.Janela }).IsUnique();
            l.HasIndex(x => x.Data);
        });
    }
}
