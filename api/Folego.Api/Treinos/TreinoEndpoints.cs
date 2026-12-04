using System.Security.Claims;
using Folego.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Treinos;

/// <summary>Catálogo de exercícios, treino (divisão e fichas) e sessões (séries registradas).</summary>
public static class TreinoEndpoints
{
    public static void MapTreino(this IEndpointRouteBuilder app)
    {
        var exercicios = app.MapGroup("/api/exercicios").WithTags("Exercícios").RequireAuthorization();
        exercicios.MapGet("/", ListarExercicios);
        exercicios.MapGet("/{slug}", ObterExercicio);
        exercicios.MapGet("/{slug}/alternativas", Alternativas);
        exercicios.MapGet("/{slug}/progresso", ProgressoAsync);

        var treino = app.MapGroup("/api/treino").WithTags("Treino").RequireAuthorization();
        treino.MapGet("/", ObterPlanoAsync);
        treino.MapPost("/gerar", GerarAsync);
        treino.MapPut("/itens/{itemId:int}", AtualizarItemAsync);

        treino.MapGet("/musculos", MusculosAsync);

        treino.MapGet("/sessoes", ListarSessoesAsync);
        treino.MapPost("/sessoes", IniciarSessaoAsync);
        treino.MapGet("/sessoes/{id:int}", ObterSessaoAsync);
        treino.MapDelete("/sessoes/{id:int}", DescartarSessaoAsync);
        treino.MapPost("/sessoes/{id:int}/series", RegistrarSerieAsync);
        treino.MapDelete("/sessoes/{id:int}/series/{serieId:int}", ApagarSerieAsync);
        treino.MapPost("/sessoes/{id:int}/finalizar", FinalizarAsync);
    }

    private static string Id(ClaimsPrincipal principal, UserManager<Usuario> usuarios) => usuarios.GetUserId(principal)!;

    private static ValidationProblem Erro(string campo, string mensagem) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [mensagem] });

    private static ProblemHttpResult Conflito(string mensagem) =>
        TypedResults.Problem(mensagem, statusCode: StatusCodes.Status409Conflict);

    // --- Exercícios ---------------------------------------------------------------------------

    private static Ok<List<ExercicioResumo>> ListarExercicios(Musculo? musculo) =>
        TypedResults.Ok(CatalogoExercicios.Todos
            .Where(e => musculo is null || e.MusculoPrincipal == musculo)
            .Select(ExercicioResumo.De)
            .ToList());

    private static Results<Ok<ExercicioDetalhe>, NotFound> ObterExercicio(string slug) =>
        CatalogoExercicios.Buscar(slug) is { } e ? TypedResults.Ok(ExercicioDetalhe.De(e)) : TypedResults.NotFound();

    private static Results<Ok<List<ExercicioResumo>>, NotFound> Alternativas(string slug) =>
        CatalogoExercicios.Buscar(slug) is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(CatalogoExercicios.Alternativas(slug).Select(ExercicioResumo.De).ToList());

    private static async Task<Results<Ok<List<PontoProgresso>>, NotFound>> ProgressoAsync(
        string slug, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, CancellationToken ct)
    {
        if (CatalogoExercicios.Buscar(slug) is null)
            return TypedResults.NotFound();

        var usuarioId = Id(principal, usuarios);
        var series = await db.SeriesRegistradas
            .Where(s => s.ExercicioSlug == slug && s.SessaoTreino!.UsuarioId == usuarioId && s.SessaoTreino.FinalizadaEm != null)
            .Select(s => new { s.SessaoTreinoId, s.SessaoTreino!.IniciadaEm, s.CargaKg, s.Repeticoes })
            .ToListAsync(ct);

        var pontos = series
            .GroupBy(s => (s.SessaoTreinoId, s.IniciadaEm))
            .OrderBy(g => g.Key.IniciadaEm)
            .Select(g =>
            {
                var cargaMax = g.Max(s => s.CargaKg);
                return new PontoProgresso(
                    g.Key.SessaoTreinoId,
                    g.Key.IniciadaEm,
                    cargaMax,
                    g.Where(s => s.CargaKg == cargaMax).Max(s => s.Repeticoes),
                    g.Sum(s => s.CargaKg * s.Repeticoes),
                    g.Count());
            })
            .ToList();

        return TypedResults.Ok(pontos);
    }

    // --- Plano de treino ----------------------------------------------------------------------

    private static async Task<Results<Ok<PlanoTreinoResposta>, NotFound>> ObterPlanoAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, ServicoTreino servico, CancellationToken ct)
    {
        var plano = await servico.CarregarPlanoAsync(Id(principal, usuarios), ct);
        return plano is null ? TypedResults.NotFound() : TypedResults.Ok(await servico.MontarPlanoAsync(plano, ct));
    }

    private static async Task<Results<Ok<PlanoTreinoResposta>, ValidationProblem, ProblemHttpResult>> GerarAsync(
        GerarTreinoRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db,
        ServicoTreino servico, TimeProvider relogio, CancellationToken ct)
    {
        var usuarioId = Id(principal, usuarios);
        var perfil = await db.Perfis.AsNoTracking().FirstOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);
        if (perfil is null)
            return Erro("perfil", "Preencha o seu perfil antes de montar o treino.");

        var dias = req.DiasPorSemana ?? perfil.DiasAcademiaPorSemana;
        if (dias is < GeradorTreino.DiasMinimos or > GeradorTreino.DiasMaximos)
            return Erro("diasPorSemana", "Escolha de 1 a 7 dias de treino por semana.");

        if (await servico.SessaoEmAndamentoAsync(usuarioId, ct) is not null)
            return Conflito("Termine ou descarte o treino em andamento antes de montar um treino novo.");

        var gerado = GeradorTreino.Gerar(dias, perfil.Objetivo);

        await using var transacao = await db.Database.BeginTransactionAsync(ct);

        // As sessões antigas continuam no histórico, só perdem o vínculo com a ficha apagada.
        var antigo = await db.PlanosTreino.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);
        if (antigo is not null)
        {
            await db.SessoesTreino
                .Where(s => s.UsuarioId == usuarioId && s.FichaTreinoId != null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.FichaTreinoId, (int?)null), ct);
            db.PlanosTreino.Remove(antigo);
            await db.SaveChangesAsync(ct);
        }

        var plano = new PlanoTreino
        {
            UsuarioId = usuarioId,
            Nome = gerado.Nome,
            Descricao = gerado.Descricao,
            DiasPorSemana = dias,
            CriadoEm = relogio.GetUtcNow(),
            Fichas = gerado.Fichas.Select((f, i) => new FichaTreino
            {
                Ordem = i,
                Letra = f.Letra,
                Nome = f.Nome,
                Itens = f.Itens.Select((item, j) => new ItemFicha
                {
                    Ordem = j,
                    ExercicioSlug = item.ExercicioSlug,
                    Series = item.Series,
                    RepsMin = item.RepsMin,
                    RepsMax = item.RepsMax,
                    DescansoSeg = item.DescansoSeg,
                }).ToList(),
            }).ToList(),
        };
        db.PlanosTreino.Add(plano);
        await db.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);

        return TypedResults.Ok(await servico.MontarPlanoAsync((await servico.CarregarPlanoAsync(usuarioId, ct))!, ct));
    }

    private static async Task<Results<Ok<ItemFichaResposta>, NotFound, ValidationProblem>> AtualizarItemAsync(
        int itemId, AtualizarItemRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db,
        CancellationToken ct)
    {
        var usuarioId = Id(principal, usuarios);
        var item = await db.ItensFicha.FirstOrDefaultAsync(i => i.Id == itemId && i.FichaTreino!.PlanoTreino!.UsuarioId == usuarioId, ct);
        if (item is null)
            return TypedResults.NotFound();

        var exercicio = CatalogoExercicios.Buscar(req.ExercicioSlug ?? "");
        var erros = new Dictionary<string, string[]>();
        if (exercicio is null)
            erros["exercicioSlug"] = ["Exercício não encontrado."];
        if (req.Series is < 1 or > 10)
            erros["series"] = ["Séries devem ficar entre 1 e 10."];
        var limite = exercicio?.Medida == Medida.Segundos ? 600 : 100;
        if (req.RepsMin < 1 || req.RepsMax > limite || req.RepsMin > req.RepsMax)
            erros["reps"] = [$"A faixa deve ficar entre 1 e {limite}, com o mínimo menor ou igual ao máximo."];
        if (req.DescansoSeg is < 0 or > 600)
            erros["descansoSeg"] = ["Descanso deve ficar entre 0 e 600 segundos."];
        if (erros.Count > 0)
            return TypedResults.ValidationProblem(erros);

        var outroIgual = await db.ItensFicha.AnyAsync(i => i.FichaTreinoId == item.FichaTreinoId && i.Id != item.Id && i.ExercicioSlug == exercicio!.Slug, ct);
        if (outroIgual)
            return Erro("exercicioSlug", "Esse exercício já está nesta ficha.");

        item.ExercicioSlug = exercicio!.Slug;
        item.Series = req.Series;
        item.RepsMin = req.RepsMin;
        item.RepsMax = req.RepsMax;
        item.DescansoSeg = req.DescansoSeg;
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(ServicoTreino.ParaResposta(item));
    }

    // --- Músculos (base do corpo 3D) ----------------------------------------------------------

    public record MusculosResposta(DateOnly De, DateOnly Ate, IReadOnlyList<MusculoSemana> Musculos, IReadOnlyList<string> Esquecidos);

    /// <summary>Séries por músculo nos últimos <paramref name="dias"/> dias (padrão: 7), só de treinos terminados.</summary>
    private static async Task<Ok<MusculosResposta>> MusculosAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, TimeProvider relogio, CancellationToken ct,
        int dias = 7)
    {
        dias = Math.Clamp(dias, 1, 90);
        var hoje = Comum.Calendario.Hoje(relogio);
        var de = hoje.AddDays(-(dias - 1));
        var desdeUtc = new DateTimeOffset(de.AddDays(-1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var usuarioId = Id(principal, usuarios);

        var series = (await db.SeriesRegistradas.AsNoTracking()
                .Where(s => s.SessaoTreino!.UsuarioId == usuarioId && s.SessaoTreino.FinalizadaEm != null
                    && s.SessaoTreino.IniciadaEm >= desdeUtc)
                .Select(s => new { s.ExercicioSlug, s.CargaKg, s.Repeticoes, s.SessaoTreino!.IniciadaEm })
                .ToListAsync(ct))
            .Where(s => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(s.IniciadaEm, Comum.Calendario.FusoBrasil).DateTime) >= de)
            .Select(s => new SerieMusculo(s.ExercicioSlug, s.CargaKg, s.Repeticoes));

        var musculos = AnaliseMusculos.Calcular(series);
        return TypedResults.Ok(new MusculosResposta(de, hoje, musculos,
            musculos.Where(m => m.Status == StatusMusculo.Esquecido).Select(m => m.Nome).ToList()));
    }

    // --- Sessões ------------------------------------------------------------------------------

    private static async Task<Ok<List<SessaoResumo>>> ListarSessoesAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, CancellationToken ct, int limite = 20)
    {
        var usuarioId = Id(principal, usuarios);
        var sessoes = await db.SessoesTreino
            .Where(s => s.UsuarioId == usuarioId)
            .OrderByDescending(s => s.IniciadaEm)
            .Take(Math.Clamp(limite, 1, 100))
            .Select(s => new
            {
                s.Id,
                s.LetraFicha,
                s.NomeFicha,
                s.IniciadaEm,
                s.FinalizadaEm,
                Series = s.Series.Select(r => new { r.ExercicioSlug, r.CargaKg, r.Repeticoes }).ToList(),
            })
            .AsSplitQuery()
            .ToListAsync(ct);

        return TypedResults.Ok(sessoes.Select(s => new SessaoResumo(
            s.Id, s.LetraFicha, s.NomeFicha, s.IniciadaEm, s.FinalizadaEm,
            s.Series.Count,
            s.Series.Select(r => r.ExercicioSlug).Distinct().Count(),
            s.Series.Sum(r => r.CargaKg * r.Repeticoes))).ToList());
    }

    private static async Task<Results<Created<SessaoResposta>, Ok<SessaoResposta>, NotFound, ProblemHttpResult>> IniciarSessaoAsync(
        IniciarSessaoRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db,
        ServicoTreino servico, TimeProvider relogio, CancellationToken ct)
    {
        var usuarioId = Id(principal, usuarios);
        var ficha = await db.FichasTreino.AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == req.FichaId && f.PlanoTreino!.UsuarioId == usuarioId, ct);
        if (ficha is null)
            return TypedResults.NotFound();

        if (await servico.SessaoEmAndamentoAsync(usuarioId, ct) is { } aberta)
        {
            return aberta.FichaTreinoId == ficha.Id
                ? TypedResults.Ok(await servico.MontarSessaoAsync(aberta, ct))
                : Conflito("Já existe um treino em andamento. Termine ou descarte antes de começar outro.");
        }

        var sessao = new SessaoTreino
        {
            UsuarioId = usuarioId,
            FichaTreinoId = ficha.Id,
            LetraFicha = ficha.Letra,
            NomeFicha = ficha.Nome,
            IniciadaEm = relogio.GetUtcNow(),
        };
        db.SessoesTreino.Add(sessao);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/treino/sessoes/{sessao.Id}", await servico.MontarSessaoAsync(sessao, ct));
    }

    private static async Task<SessaoTreino?> BuscarSessaoAsync(FolegoDbContext db, int id, string usuarioId, CancellationToken ct) =>
        await db.SessoesTreino.FirstOrDefaultAsync(s => s.Id == id && s.UsuarioId == usuarioId, ct);

    private static async Task<Results<Ok<SessaoResposta>, NotFound>> ObterSessaoAsync(
        int id, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, ServicoTreino servico,
        CancellationToken ct)
    {
        var sessao = await BuscarSessaoAsync(db, id, Id(principal, usuarios), ct);
        return sessao is null ? TypedResults.NotFound() : TypedResults.Ok(await servico.MontarSessaoAsync(sessao, ct));
    }

    private static async Task<Results<NoContent, NotFound>> DescartarSessaoAsync(
        int id, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, CancellationToken ct)
    {
        var sessao = await BuscarSessaoAsync(db, id, Id(principal, usuarios), ct);
        if (sessao is null)
            return TypedResults.NotFound();

        db.SessoesTreino.Remove(sessao);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Created<SerieResposta>, NotFound, ValidationProblem, ProblemHttpResult>> RegistrarSerieAsync(
        int id, RegistrarSerieRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db,
        TimeProvider relogio, CancellationToken ct)
    {
        var sessao = await BuscarSessaoAsync(db, id, Id(principal, usuarios), ct);
        if (sessao is null)
            return TypedResults.NotFound();
        if (sessao.FinalizadaEm is not null)
            return Conflito("Este treino já foi terminado.");

        var exercicio = CatalogoExercicios.Buscar(req.ExercicioSlug ?? "");
        var erros = new Dictionary<string, string[]>();
        if (exercicio is null)
            erros["exercicioSlug"] = ["Exercício não encontrado."];
        if (req.CargaKg is < 0 or > 1000)
            erros["cargaKg"] = ["Carga deve ficar entre 0 e 1000 kg."];
        var limite = exercicio?.Medida == Medida.Segundos ? 3600 : 500;
        if (req.Repeticoes < 1 || req.Repeticoes > limite)
            erros["repeticoes"] = [exercicio?.Medida == Medida.Segundos ? "Informe o tempo em segundos." : "Informe quantas repetições fez."];
        if (erros.Count > 0)
            return TypedResults.ValidationProblem(erros);

        var ordem = await db.SeriesRegistradas.CountAsync(s => s.SessaoTreinoId == id && s.ExercicioSlug == exercicio!.Slug, ct) + 1;
        var serie = new SerieRegistrada
        {
            SessaoTreinoId = id,
            ExercicioSlug = exercicio!.Slug,
            Ordem = ordem,
            CargaKg = exercicio.UsaCarga ? Math.Round(req.CargaKg, 2, MidpointRounding.AwayFromZero) : 0,
            Repeticoes = req.Repeticoes,
            RegistradaEm = relogio.GetUtcNow(),
        };
        db.SeriesRegistradas.Add(serie);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/treino/sessoes/{id}/series/{serie.Id}", ServicoTreino.ParaResposta(serie));
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> ApagarSerieAsync(
        int id, int serieId, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, CancellationToken ct)
    {
        var sessao = await BuscarSessaoAsync(db, id, Id(principal, usuarios), ct);
        if (sessao is null)
            return TypedResults.NotFound();
        if (sessao.FinalizadaEm is not null)
            return Conflito("Este treino já foi terminado.");

        var serie = await db.SeriesRegistradas.FirstOrDefaultAsync(s => s.Id == serieId && s.SessaoTreinoId == id, ct);
        if (serie is null)
            return TypedResults.NotFound();

        db.SeriesRegistradas.Remove(serie);
        await db.SaveChangesAsync(ct);

        // Renumera as séries seguintes do mesmo exercício (1, 2, 3…).
        await db.SeriesRegistradas
            .Where(s => s.SessaoTreinoId == id && s.ExercicioSlug == serie.ExercicioSlug && s.Ordem > serie.Ordem)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Ordem, x => x.Ordem - 1), ct);

        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<SessaoResposta>, NotFound, ValidationProblem, ProblemHttpResult>> FinalizarAsync(
        int id, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, ServicoTreino servico,
        TimeProvider relogio, CancellationToken ct)
    {
        var sessao = await BuscarSessaoAsync(db, id, Id(principal, usuarios), ct);
        if (sessao is null)
            return TypedResults.NotFound();
        if (sessao.FinalizadaEm is not null)
            return Conflito("Este treino já foi terminado.");
        if (!await db.SeriesRegistradas.AnyAsync(s => s.SessaoTreinoId == id, ct))
            return Erro("series", "Registre pelo menos uma série ou descarte o treino.");

        sessao.FinalizadaEm = relogio.GetUtcNow();
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(await servico.MontarSessaoAsync(sessao, ct));
    }
}
