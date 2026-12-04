using System.Security.Claims;
using Folego.Api.Comum;
using Folego.Api.Data;
using Folego.Api.Perfis;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Nutricao;

// --- Respostas ---

public record AlimentoResumo(int Id, string Nome, string Grupo, double Kcal, double ProteinaG, double CarboidratoG, double GorduraG)
{
    public static AlimentoResumo De(Alimento a) =>
        new(a.Id, a.Nome, a.Grupo, a.Kcal ?? 0, a.ProteinaG ?? 0, a.CarboidratoG ?? 0, a.GorduraG ?? 0);
}

public record ItemDiario(int Id, Refeicao Refeicao, AlimentoResumo Alimento, decimal Gramas, Nutrientes Nutrientes);

public record RefeicaoDiario(Refeicao Refeicao, string Nome, Nutrientes Totais, IReadOnlyList<ItemDiario> Itens);

public record MetasDiario(int Kcal, int ProteinaG, int CarboidratoG, int GorduraG);

public record DiarioResposta(DateOnly Data, MetasDiario? Metas, Nutrientes Totais, IReadOnlyList<RefeicaoDiario> Refeicoes, string Fonte);

public record ItemFavoritaResposta(AlimentoResumo Alimento, decimal Gramas, Nutrientes Nutrientes);

public record FavoritaResposta(int Id, string Nome, Nutrientes Totais, IReadOnlyList<ItemFavoritaResposta> Itens);

// --- Pedidos ---

public record RegistrarAlimentoRequest(DateOnly? Data, Refeicao Refeicao, int AlimentoId, decimal Gramas);

public record AtualizarRegistroRequest(Refeicao Refeicao, decimal Gramas);

public record ItemFavoritaRequest(int AlimentoId, decimal Gramas);

public record CriarFavoritaRequest(string Nome, IReadOnlyList<ItemFavoritaRequest> Itens);

public record FavoritaDoDiarioRequest(string Nome, DateOnly Data, Refeicao Refeicao);

public record UsarFavoritaRequest(DateOnly? Data, Refeicao Refeicao);

public record ItemCardapioResposta(AlimentoResumo Alimento, decimal Gramas, Nutrientes Nutrientes);

public record RefeicaoCardapioResposta(Refeicao Refeicao, string Nome, int MetaKcal, Nutrientes Totais, IReadOnlyList<ItemCardapioResposta> Itens);

public record CardapioResposta(DateOnly Data, int MetaKcal, Nutrientes Totais, IReadOnlyList<RefeicaoCardapioResposta> Refeicoes, string Aviso);

public record RegistrarCardapioRequest(DateOnly? Data, Refeicao Refeicao);

/// <summary>Busca na TACO, diário de refeições e refeições favoritas.</summary>
public static class NutricaoEndpoints
{
    private const decimal GramasMax = 5000;

    public static void MapNutricao(this IEndpointRouteBuilder app)
    {
        var alimentos = app.MapGroup("/api/alimentos").WithTags("Alimentos").RequireAuthorization();
        alimentos.MapGet("/", (string? busca, int? limite) =>
            TypedResults.Ok(CatalogoAlimentos.Pesquisar(busca, limite ?? 20).Select(AlimentoResumo.De).ToList()));
        alimentos.MapGet("/{id:int}", Results<Ok<Alimento>, NotFound> (int id) =>
            CatalogoAlimentos.Buscar(id) is { } a ? TypedResults.Ok(a) : TypedResults.NotFound());

        var diario = app.MapGroup("/api/diario").WithTags("Diário").RequireAuthorization();
        diario.MapGet("/", ObterDiarioAsync);
        diario.MapPost("/", RegistrarAsync);
        diario.MapPut("/{id:int}", AtualizarAsync);
        diario.MapDelete("/{id:int}", ApagarAsync);

        var favoritas = app.MapGroup("/api/favoritas").WithTags("Favoritas").RequireAuthorization();
        favoritas.MapGet("/", ListarFavoritasAsync);
        favoritas.MapPost("/", CriarFavoritaAsync);
        favoritas.MapPost("/do-diario", FavoritaDoDiarioAsync);
        favoritas.MapDelete("/{id:int}", ApagarFavoritaAsync);
        favoritas.MapPost("/{id:int}/registrar", UsarFavoritaAsync);

        var cardapio = app.MapGroup("/api/cardapio").WithTags("Cardápio").RequireAuthorization();
        cardapio.MapGet("/", ObterCardapioAsync);
        cardapio.MapPost("/registrar", RegistrarCardapioAsync);
    }

    // --- Cardápio sugerido ----------------------------------------------------------------------

    /// <summary>Gera o cardápio do dia, ou devolve o motivo de não gerar (sem perfil ou plano bloqueado).</summary>
    private static async Task<(IReadOnlyList<RefeicaoCardapio>? Cardapio, int MetaKcal, IResult? Erro)> GerarCardapioAsync(
        ServicoPlano planos, string usuarioId, DateOnly data, CancellationToken ct)
    {
        var perfil = await planos.PerfilAsync(usuarioId, ct);
        if (perfil is null)
            return (null, 0, Erro("perfil", "Preencha o seu perfil para receber uma sugestão de cardápio."));

        var resultado = planos.Calcular(perfil);
        if (resultado.Plano is null)
            return (null, 0, TypedResults.Problem(resultado.Bloqueio, statusCode: StatusCodes.Status409Conflict));

        var restricoes = new RestricoesCardapio(perfil.Vegetariano, perfil.Vegano, perfil.SemLactose, perfil.SemGluten, perfil.Alergias);
        return (GeradorCardapio.Gerar(resultado.Plano.MetaKcal, data, restricoes), resultado.Plano.MetaKcal, null);
    }

    private static async Task<IResult> ObterCardapioAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, ServicoPlano planos, TimeProvider relogio,
        CancellationToken ct, DateOnly? data = null)
    {
        var dia = data ?? Calendario.Hoje(relogio);
        var (cardapio, meta, erro) = await GerarCardapioAsync(planos, Id(principal, usuarios), dia, ct);
        if (erro is not null)
            return erro;

        var refeicoes = cardapio!.Select(r => new RefeicaoCardapioResposta(
            r.Refeicao, NomeRefeicao(r.Refeicao), r.MetaKcal, r.Totais.Arredondado(),
            r.Itens.Select(i => new ItemCardapioResposta(AlimentoResumo.De(i.Alimento), i.Gramas, i.Nutrientes.Arredondado())).ToList()))
            .ToList();

        return TypedResults.Ok(new CardapioResposta(
            dia, meta, Nutrientes.Somar(cardapio!.Select(r => r.Totais)).Arredondado(), refeicoes,
            "Sugestão feita por regras a partir da sua meta e das suas restrições. Não é uma dieta prescrita: "
            + "ajuste ao seu gosto e, se precisar, converse com um nutricionista."));
    }

    /// <summary>Registra no diário a refeição sugerida (todos os itens de uma vez).</summary>
    private static async Task<IResult> RegistrarCardapioAsync(
        RegistrarCardapioRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db,
        ServicoPlano planos, TimeProvider relogio, CancellationToken ct)
    {
        var data = req.Data ?? Calendario.Hoje(relogio);
        if (ValidarData(data, relogio) is { } erroData)
            return erroData;
        if (!Enum.IsDefined(req.Refeicao))
            return Erro("refeicao", "Escolha a refeição.");

        var usuarioId = Id(principal, usuarios);
        var (cardapio, _, erro) = await GerarCardapioAsync(planos, usuarioId, data, ct);
        if (erro is not null)
            return erro;

        var agora = relogio.GetUtcNow();
        db.RegistrosAlimentos.AddRange(cardapio!.Single(r => r.Refeicao == req.Refeicao).Itens.Select((i, n) => new RegistroAlimento
        {
            UsuarioId = usuarioId,
            Data = data,
            Refeicao = req.Refeicao,
            AlimentoId = i.Alimento.Id,
            Gramas = i.Gramas,
            RegistradoEm = agora.AddMilliseconds(n),
        }));
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(await MontarDiarioAsync(db, planos, usuarioId, data, ct));
    }

    public static string NomeRefeicao(Refeicao r) => r switch
    {
        Refeicao.CafeDaManha => "Café da manhã",
        Refeicao.Almoco => "Almoço",
        Refeicao.Lanche => "Lanche",
        Refeicao.Jantar => "Jantar",
        Refeicao.Ceia => "Ceia",
        _ => r.ToString(),
    };

    private static string Id(ClaimsPrincipal p, UserManager<Usuario> u) => u.GetUserId(p)!;

    private static ValidationProblem Erro(string campo, string mensagem) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [mensagem] });

    private static ValidationProblem? ValidarData(DateOnly data, TimeProvider relogio) =>
        Calendario.Editavel(data, Calendario.Hoje(relogio))
            ? null
            : Erro("data", $"Só dá para registrar de hoje até {Calendario.DiasEditaveis} dias atrás.");

    private static Dictionary<string, string[]> ValidarItem(Refeicao refeicao, int alimentoId, decimal gramas)
    {
        var erros = new Dictionary<string, string[]>();
        if (!Enum.IsDefined(refeicao))
            erros["refeicao"] = ["Escolha a refeição."];
        if (CatalogoAlimentos.Buscar(alimentoId) is null)
            erros["alimentoId"] = ["Alimento não encontrado."];
        if (gramas is <= 0 or > GramasMax)
            erros["gramas"] = [$"Informe de 1 a {GramasMax:0} gramas."];
        return erros;
    }

    // --- Diário ---------------------------------------------------------------------------------

    private static async Task<Results<Ok<DiarioResposta>, ValidationProblem>> ObterDiarioAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, ServicoPlano planos,
        TimeProvider relogio, CancellationToken ct, DateOnly? data = null)
    {
        var dia = data ?? Calendario.Hoje(relogio);
        if (dia > Calendario.Hoje(relogio))
            return Erro("data", "Ainda não chegamos nesse dia.");
        return TypedResults.Ok(await MontarDiarioAsync(db, planos, Id(principal, usuarios), dia, ct));
    }

    private static async Task<Results<Created<DiarioResposta>, ValidationProblem>> RegistrarAsync(
        RegistrarAlimentoRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db,
        ServicoPlano planos, TimeProvider relogio, CancellationToken ct)
    {
        var data = req.Data ?? Calendario.Hoje(relogio);
        if (ValidarData(data, relogio) is { } erroData)
            return erroData;
        if (ValidarItem(req.Refeicao, req.AlimentoId, req.Gramas) is { Count: > 0 } erros)
            return TypedResults.ValidationProblem(erros);

        var usuarioId = Id(principal, usuarios);
        db.RegistrosAlimentos.Add(new RegistroAlimento
        {
            UsuarioId = usuarioId,
            Data = data,
            Refeicao = req.Refeicao,
            AlimentoId = req.AlimentoId,
            Gramas = Math.Round(req.Gramas, 1, MidpointRounding.AwayFromZero),
            RegistradoEm = relogio.GetUtcNow(),
        });
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/diario?data={data:yyyy-MM-dd}", await MontarDiarioAsync(db, planos, usuarioId, data, ct));
    }

    private static async Task<Results<Ok<DiarioResposta>, NotFound, ValidationProblem>> AtualizarAsync(
        int id, AtualizarRegistroRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db,
        ServicoPlano planos, TimeProvider relogio, CancellationToken ct)
    {
        var usuarioId = Id(principal, usuarios);
        var registro = await db.RegistrosAlimentos.FirstOrDefaultAsync(r => r.Id == id && r.UsuarioId == usuarioId, ct);
        if (registro is null)
            return TypedResults.NotFound();
        if (ValidarData(registro.Data, relogio) is { } erroData)
            return erroData;
        if (ValidarItem(req.Refeicao, registro.AlimentoId, req.Gramas) is { Count: > 0 } erros)
            return TypedResults.ValidationProblem(erros);

        registro.Refeicao = req.Refeicao;
        registro.Gramas = Math.Round(req.Gramas, 1, MidpointRounding.AwayFromZero);
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(await MontarDiarioAsync(db, planos, usuarioId, registro.Data, ct));
    }

    private static async Task<Results<Ok<DiarioResposta>, NotFound>> ApagarAsync(
        int id, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, ServicoPlano planos,
        CancellationToken ct)
    {
        var usuarioId = Id(principal, usuarios);
        var registro = await db.RegistrosAlimentos.FirstOrDefaultAsync(r => r.Id == id && r.UsuarioId == usuarioId, ct);
        if (registro is null)
            return TypedResults.NotFound();

        db.RegistrosAlimentos.Remove(registro);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await MontarDiarioAsync(db, planos, usuarioId, registro.Data, ct));
    }

    private static async Task<DiarioResposta> MontarDiarioAsync(
        FolegoDbContext db, ServicoPlano planos, string usuarioId, DateOnly data, CancellationToken ct)
    {
        var registros = await db.RegistrosAlimentos.AsNoTracking()
            .Where(r => r.UsuarioId == usuarioId && r.Data == data)
            .OrderBy(r => r.RegistradoEm).ThenBy(r => r.Id)
            .ToListAsync(ct);

        var itens = registros
            .Select(r => (Registro: r, Alimento: CatalogoAlimentos.Buscar(r.AlimentoId)))
            .Where(x => x.Alimento is not null)
            .Select(x => new ItemDiario(x.Registro.Id, x.Registro.Refeicao, AlimentoResumo.De(x.Alimento!), x.Registro.Gramas,
                Nutrientes.De(x.Alimento!, x.Registro.Gramas)))
            .ToList();

        var refeicoes = Enum.GetValues<Refeicao>()
            .Select(r =>
            {
                var daRefeicao = itens.Where(i => i.Refeicao == r).ToList();
                return new RefeicaoDiario(r, NomeRefeicao(r), Nutrientes.Somar(daRefeicao.Select(i => i.Nutrientes)).Arredondado(),
                    daRefeicao.Select(i => i with { Nutrientes = i.Nutrientes.Arredondado() }).ToList());
            })
            .ToList();

        var plano = (await planos.CalcularAsync(usuarioId, ct))?.Plano;
        var metas = plano is null
            ? null
            : new MetasDiario(plano.MetaKcal, plano.Macros.ProteinaG, plano.Macros.CarboidratoG, plano.Macros.GorduraG);

        return new DiarioResposta(data, metas, Nutrientes.Somar(itens.Select(i => i.Nutrientes)).Arredondado(), refeicoes,
            CatalogoAlimentos.Fonte);
    }

    // --- Favoritas ------------------------------------------------------------------------------

    private static FavoritaResposta ParaResposta(RefeicaoFavorita f)
    {
        var itens = f.Itens.OrderBy(i => i.Ordem)
            .Select(i => (Item: i, Alimento: CatalogoAlimentos.Buscar(i.AlimentoId)))
            .Where(x => x.Alimento is not null)
            .Select(x => new ItemFavoritaResposta(AlimentoResumo.De(x.Alimento!), x.Item.Gramas, Nutrientes.De(x.Alimento!, x.Item.Gramas)))
            .ToList();
        return new FavoritaResposta(f.Id, f.Nome, Nutrientes.Somar(itens.Select(i => i.Nutrientes)).Arredondado(),
            itens.Select(i => i with { Nutrientes = i.Nutrientes.Arredondado() }).ToList());
    }

    private static async Task<Ok<List<FavoritaResposta>>> ListarFavoritasAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, CancellationToken ct)
    {
        var usuarioId = Id(principal, usuarios);
        var favoritas = await db.RefeicoesFavoritas.AsNoTracking().Include(f => f.Itens)
            .Where(f => f.UsuarioId == usuarioId)
            .OrderBy(f => f.Nome)
            .ToListAsync(ct);
        return TypedResults.Ok(favoritas.Select(ParaResposta).ToList());
    }

    private static async Task<Results<Created<FavoritaResposta>, ValidationProblem>> SalvarFavoritaAsync(
        FolegoDbContext db, string usuarioId, string? nome, IReadOnlyList<ItemFavoritaRequest>? itens, TimeProvider relogio,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(nome) || nome.Trim().Length > 60)
            return Erro("nome", "Dê um nome de até 60 caracteres (ex.: Almoço de sempre).");
        if (itens is null || itens.Count is 0 or > 30)
            return Erro("itens", "A refeição precisa ter de 1 a 30 alimentos.");
        foreach (var i in itens)
        {
            if (ValidarItem(Refeicao.Almoco, i.AlimentoId, i.Gramas) is { Count: > 0 } erros)
                return TypedResults.ValidationProblem(erros);
        }

        var favorita = new RefeicaoFavorita
        {
            UsuarioId = usuarioId,
            Nome = nome.Trim(),
            CriadaEm = relogio.GetUtcNow(),
            Itens = itens.Select((i, ordem) => new ItemFavorita
            {
                Ordem = ordem,
                AlimentoId = i.AlimentoId,
                Gramas = Math.Round(i.Gramas, 1, MidpointRounding.AwayFromZero),
            }).ToList(),
        };
        db.RefeicoesFavoritas.Add(favorita);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/favoritas/{favorita.Id}", ParaResposta(favorita));
    }

    private static Task<Results<Created<FavoritaResposta>, ValidationProblem>> CriarFavoritaAsync(
        CriarFavoritaRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db,
        TimeProvider relogio, CancellationToken ct) =>
        SalvarFavoritaAsync(db, Id(principal, usuarios), req.Nome, req.Itens, relogio, ct);

    /// <summary>Salva como favorita o que foi registrado numa refeição do diário.</summary>
    private static async Task<Results<Created<FavoritaResposta>, ValidationProblem>> FavoritaDoDiarioAsync(
        FavoritaDoDiarioRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db,
        TimeProvider relogio, CancellationToken ct)
    {
        var usuarioId = Id(principal, usuarios);
        var itens = await db.RegistrosAlimentos.AsNoTracking()
            .Where(r => r.UsuarioId == usuarioId && r.Data == req.Data && r.Refeicao == req.Refeicao)
            .OrderBy(r => r.RegistradoEm).ThenBy(r => r.Id)
            .Select(r => new ItemFavoritaRequest(r.AlimentoId, r.Gramas))
            .ToListAsync(ct);
        if (itens.Count == 0)
            return Erro("itens", "Essa refeição ainda não tem nada registrado.");

        return await SalvarFavoritaAsync(db, usuarioId, req.Nome, itens, relogio, ct);
    }

    private static async Task<Results<NoContent, NotFound>> ApagarFavoritaAsync(
        int id, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, CancellationToken ct)
    {
        var usuarioId = Id(principal, usuarios);
        var apagadas = await db.RefeicoesFavoritas.Where(f => f.Id == id && f.UsuarioId == usuarioId).ExecuteDeleteAsync(ct);
        return apagadas == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    /// <summary>Registra no diário todos os alimentos da favorita, de uma vez.</summary>
    private static async Task<Results<Ok<DiarioResposta>, NotFound, ValidationProblem>> UsarFavoritaAsync(
        int id, UsarFavoritaRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db,
        ServicoPlano planos, TimeProvider relogio, CancellationToken ct)
    {
        var usuarioId = Id(principal, usuarios);
        var favorita = await db.RefeicoesFavoritas.AsNoTracking().Include(f => f.Itens)
            .FirstOrDefaultAsync(f => f.Id == id && f.UsuarioId == usuarioId, ct);
        if (favorita is null)
            return TypedResults.NotFound();

        var data = req.Data ?? Calendario.Hoje(relogio);
        if (ValidarData(data, relogio) is { } erroData)
            return erroData;
        if (!Enum.IsDefined(req.Refeicao))
            return Erro("refeicao", "Escolha a refeição.");

        var agora = relogio.GetUtcNow();
        db.RegistrosAlimentos.AddRange(favorita.Itens
            .Where(i => CatalogoAlimentos.Buscar(i.AlimentoId) is not null)
            .OrderBy(i => i.Ordem)
            .Select((i, n) => new RegistroAlimento
            {
                UsuarioId = usuarioId,
                Data = data,
                Refeicao = req.Refeicao,
                AlimentoId = i.AlimentoId,
                Gramas = i.Gramas,
                RegistradoEm = agora.AddMilliseconds(n), // mantém a ordem da favorita
            }));
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(await MontarDiarioAsync(db, planos, usuarioId, data, ct));
    }
}
