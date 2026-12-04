using System.Security.Claims;
using Folego.Api.Comum;
using Folego.Api.Data;
using Folego.Api.Perfis;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

namespace Folego.Api.Nutricao;

public record ReceitaResumo(
    string Slug,
    string Nome,
    CategoriaReceita Categoria,
    string CategoriaNome,
    int TempoMinutos,
    Nutrientes PorPorcao,
    bool ServeParaVoce);

public record IngredienteResposta(string Medida, AlimentoResumo? Alimento, decimal Gramas);

public record ReceitaDetalhe(
    string Slug,
    string Nome,
    CategoriaReceita Categoria,
    string CategoriaNome,
    int Porcoes,
    int TempoMinutos,
    Nutrientes PorPorcao,
    bool ServeParaVoce,
    IReadOnlyList<IngredienteResposta> Ingredientes,
    IReadOnlyList<string> Preparo,
    string Dica,
    string Fonte);

public record RegistrarReceitaRequest(DateOnly? Data, Refeicao Refeicao, decimal Porcoes = 1);

/// <summary>Receitas fit (banco fixo), filtradas pelas restrições do perfil e ordenadas pelo objetivo.</summary>
public static class ReceitasEndpoints
{
    public static void MapReceitas(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/receitas").WithTags("Receitas").RequireAuthorization();
        grupo.MapGet("/", ListarAsync);
        grupo.MapGet("/{slug}", ObterAsync);
        grupo.MapPost("/{slug}/registrar", RegistrarAsync);
    }

    private static async Task<(RestricoesCardapio Restricoes, Objetivo? Objetivo)> PreferenciasAsync(
        ServicoPlano planos, string usuarioId, CancellationToken ct)
    {
        var p = await planos.PerfilAsync(usuarioId, ct);
        return p is null
            ? (RestricoesCardapio.Nenhuma, null)
            : (new RestricoesCardapio(p.Vegetariano, p.Vegano, p.SemLactose, p.SemGluten, p.Alergias), p.Objetivo);
    }

    /// <summary>
    /// Por padrão só as que servem para a pessoa (restrições e alergias); <c>todas=true</c> mostra todas, marcando.
    /// Ganhar massa: mais proteína primeiro. Emagrecer: menos calorias primeiro.
    /// </summary>
    private static async Task<Ok<List<ReceitaResumo>>> ListarAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, ServicoPlano planos, CancellationToken ct,
        CategoriaReceita? categoria = null, bool todas = false)
    {
        var (restricoes, objetivo) = await PreferenciasAsync(planos, usuarios.GetUserId(principal)!, ct);

        var lista = CatalogoReceitas.Todas
            .Where(r => categoria is null || r.Categoria == categoria)
            .Select(r => (Receita: r, Nutrientes: r.PorPorcao(), Serve: CatalogoReceitas.Permitida(r, restricoes)))
            .Where(x => todas || x.Serve);

        lista = objetivo switch
        {
            Objetivo.GanharMassa => lista.OrderByDescending(x => x.Nutrientes.ProteinaG),
            Objetivo.Emagrecer => lista.OrderBy(x => x.Nutrientes.Kcal),
            _ => lista.OrderBy(x => x.Receita.Nome),
        };

        return TypedResults.Ok(lista
            .Select(x => new ReceitaResumo(x.Receita.Slug, x.Receita.Nome, x.Receita.Categoria,
                CatalogoReceitas.NomeCategoria(x.Receita.Categoria), x.Receita.TempoMinutos, x.Nutrientes.Arredondado(), x.Serve))
            .ToList());
    }

    private static async Task<Results<Ok<ReceitaDetalhe>, NotFound>> ObterAsync(
        string slug, ClaimsPrincipal principal, UserManager<Usuario> usuarios, ServicoPlano planos, CancellationToken ct)
    {
        if (CatalogoReceitas.Buscar(slug) is not { } r)
            return TypedResults.NotFound();

        var (restricoes, _) = await PreferenciasAsync(planos, usuarios.GetUserId(principal)!, ct);
        return TypedResults.Ok(new ReceitaDetalhe(
            r.Slug, r.Nome, r.Categoria, CatalogoReceitas.NomeCategoria(r.Categoria), r.Porcoes, r.TempoMinutos,
            r.PorPorcao().Arredondado(), CatalogoReceitas.Permitida(r, restricoes),
            r.Ingredientes.Select(i => new IngredienteResposta(i.Medida,
                i.AlimentoId is { } id ? AlimentoResumo.De(CatalogoAlimentos.Buscar(id)!) : null, i.Gramas)).ToList(),
            r.Preparo, r.Dica, CatalogoAlimentos.Fonte));
    }

    /// <summary>Registra no diário as porções comidas (cada ingrediente da TACO, proporcional).</summary>
    private static async Task<IResult> RegistrarAsync(
        string slug, RegistrarReceitaRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db,
        TimeProvider relogio, CancellationToken ct)
    {
        if (CatalogoReceitas.Buscar(slug) is not { } r)
            return TypedResults.NotFound();

        var hoje = Calendario.Hoje(relogio);
        var data = req.Data ?? hoje;
        var erros = new Dictionary<string, string[]>();
        if (!Calendario.Editavel(data, hoje))
            erros["data"] = [$"Só dá para registrar de hoje até {Calendario.DiasEditaveis} dias atrás."];
        if (!Enum.IsDefined(req.Refeicao))
            erros["refeicao"] = ["Escolha a refeição."];
        if (req.Porcoes is < 0.25m or > 10)
            erros["porcoes"] = ["Informe de 0,25 a 10 porções."];
        if (erros.Count > 0)
            return TypedResults.ValidationProblem(erros);

        var usuarioId = usuarios.GetUserId(principal)!;
        var agora = relogio.GetUtcNow();
        db.RegistrosAlimentos.AddRange(r.Ingredientes
            .Where(i => i.AlimentoId is not null)
            .Select((i, n) => new RegistroAlimento
            {
                UsuarioId = usuarioId,
                Data = data,
                Refeicao = req.Refeicao,
                AlimentoId = i.AlimentoId!.Value,
                Gramas = Math.Max(1, Math.Round(i.Gramas * req.Porcoes / r.Porcoes, 1, MidpointRounding.AwayFromZero)),
                RegistradoEm = agora.AddMilliseconds(n),
            }));
        await db.SaveChangesAsync(ct);

        return TypedResults.NoContent();
    }
}
