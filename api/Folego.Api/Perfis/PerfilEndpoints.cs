using System.Security.Claims;
using Folego.Api.Comum;
using Folego.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Perfis;

public record PerfilRequest(
    DateOnly DataNascimento,
    Sexo Sexo,
    int AlturaCm,
    decimal PesoKg,
    decimal? PesoMetaKg,
    NivelAtividade NivelAtividade,
    Objetivo Objetivo,
    int DiasAcademiaPorSemana,
    bool Vegetariano,
    bool Vegano,
    bool SemLactose,
    bool SemGluten,
    string? Alergias,
    bool GestanteOuAmamentando,
    bool CondicaoSaudeDieta,
    bool HistoricoTranstornoAlimentar);

public record PerfilResposta(
    DateOnly DataNascimento,
    int Idade,
    Sexo Sexo,
    int AlturaCm,
    decimal PesoKg,
    decimal? PesoMetaKg,
    NivelAtividade NivelAtividade,
    Objetivo Objetivo,
    int DiasAcademiaPorSemana,
    bool Vegetariano,
    bool Vegano,
    bool SemLactose,
    bool SemGluten,
    string? Alergias,
    bool GestanteOuAmamentando,
    bool CondicaoSaudeDieta,
    bool HistoricoTranstornoAlimentar,
    DateTimeOffset AtualizadoEm);

/// <summary>Perfil (dados e metas) e o plano calculado a partir dele. Tudo da pessoa logada.</summary>
public static class PerfilEndpoints
{
    public static RouteGroupBuilder MapPerfil(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/perfil").WithTags("Perfil").RequireAuthorization();

        grupo.MapGet("/", ObterAsync);
        grupo.MapPut("/", SalvarAsync);
        grupo.MapGet("/plano", PlanoAsync);

        return grupo;
    }

    private static async Task<Results<Ok<PerfilResposta>, NotFound>> ObterAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, TimeProvider relogio, CancellationToken ct)
    {
        var perfil = await db.Perfis.AsNoTracking().FirstOrDefaultAsync(p => p.UsuarioId == usuarios.GetUserId(principal), ct);
        return perfil is null ? TypedResults.NotFound() : TypedResults.Ok(ParaResposta(perfil, Hoje(relogio)));
    }

    private static async Task<Results<Ok<PerfilResposta>, ValidationProblem>> SalvarAsync(
        PerfilRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, TimeProvider relogio,
        CancellationToken ct)
    {
        var hoje = Hoje(relogio);
        if (Validar(req, hoje) is { Count: > 0 } erros)
            return TypedResults.ValidationProblem(erros);

        var usuarioId = usuarios.GetUserId(principal)!;
        var perfil = await db.Perfis.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);
        if (perfil is null)
        {
            perfil = new Perfil { UsuarioId = usuarioId };
            db.Perfis.Add(perfil);
        }

        perfil.DataNascimento = req.DataNascimento;
        perfil.Sexo = req.Sexo;
        perfil.AlturaCm = req.AlturaCm;
        perfil.PesoKg = Math.Round(req.PesoKg, 1, MidpointRounding.AwayFromZero);
        perfil.PesoMetaKg = req.PesoMetaKg is { } meta ? Math.Round(meta, 1, MidpointRounding.AwayFromZero) : null;
        perfil.NivelAtividade = req.NivelAtividade;
        // Objetivo novo = plano novo: o ajuste acumulado pelos check-ins recomeça do zero.
        if (perfil.Objetivo != req.Objetivo)
            perfil.AjusteKcal = 0;
        perfil.Objetivo = req.Objetivo;
        perfil.DiasAcademiaPorSemana = req.DiasAcademiaPorSemana;
        perfil.Vegetariano = req.Vegetariano || req.Vegano;
        perfil.Vegano = req.Vegano;
        perfil.SemLactose = req.SemLactose;
        perfil.SemGluten = req.SemGluten;
        perfil.Alergias = string.IsNullOrWhiteSpace(req.Alergias) ? null : req.Alergias.Trim();
        perfil.GestanteOuAmamentando = req.Sexo == Sexo.Feminino && req.GestanteOuAmamentando;
        perfil.CondicaoSaudeDieta = req.CondicaoSaudeDieta;
        perfil.HistoricoTranstornoAlimentar = req.HistoricoTranstornoAlimentar;
        perfil.AtualizadoEm = relogio.GetUtcNow();

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(ParaResposta(perfil, hoje));
    }

    private static async Task<Results<Ok<ResultadoPlano>, NotFound>> PlanoAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, ServicoPlano planos, CancellationToken ct) =>
        await planos.CalcularAsync(usuarios.GetUserId(principal)!, ct) is { } resultado
            ? TypedResults.Ok(resultado)
            : TypedResults.NotFound();

    private static Dictionary<string, string[]> Validar(PerfilRequest req, DateOnly hoje)
    {
        var erros = new Dictionary<string, string[]>();
        void Erro(string campo, string mensagem) => erros[campo] = [mensagem];

        var idade = CalculadoraPlano.CalcularIdade(req.DataNascimento, hoje);
        if (req.DataNascimento > hoje || idade > 110)
            Erro("dataNascimento", "Data de nascimento inválida.");
        if (!Enum.IsDefined(req.Sexo))
            Erro("sexo", "Escolha uma opção.");
        if (req.AlturaCm is < 100 or > 250)
            Erro("alturaCm", "Altura deve ficar entre 100 e 250 cm.");
        if (req.PesoKg is < 25 or > 350)
            Erro("pesoKg", "Peso deve ficar entre 25 e 350 kg.");
        if (req.PesoMetaKg is < 25 or > 350)
            Erro("pesoMetaKg", "Peso meta deve ficar entre 25 e 350 kg.");
        if (!Enum.IsDefined(req.NivelAtividade))
            Erro("nivelAtividade", "Escolha uma opção.");
        if (!Enum.IsDefined(req.Objetivo))
            Erro("objetivo", "Escolha uma opção.");
        if (req.DiasAcademiaPorSemana is < 0 or > 7)
            Erro("diasAcademiaPorSemana", "Dias de academia devem ficar entre 0 e 7.");
        if (req.Alergias?.Trim().Length > 500)
            Erro("alergias", "Use até 500 caracteres.");

        return erros;
    }

    private static DateOnly Hoje(TimeProvider relogio) => Calendario.Hoje(relogio);

    private static PerfilResposta ParaResposta(Perfil p, DateOnly hoje) => new(
        p.DataNascimento,
        CalculadoraPlano.CalcularIdade(p.DataNascimento, hoje),
        p.Sexo,
        p.AlturaCm,
        p.PesoKg,
        p.PesoMetaKg,
        p.NivelAtividade,
        p.Objetivo,
        p.DiasAcademiaPorSemana,
        p.Vegetariano,
        p.Vegano,
        p.SemLactose,
        p.SemGluten,
        p.Alergias,
        p.GestanteOuAmamentando,
        p.CondicaoSaudeDieta,
        p.HistoricoTranstornoAlimentar,
        p.AtualizadoEm);
}
