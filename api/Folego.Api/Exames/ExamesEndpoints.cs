using System.Security.Claims;
using Folego.Api.Comum;
using Folego.Api.Data;
using Folego.Api.Nutricao;
using Folego.Api.Perfis;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Folego.Api.Exames;

public record ResultadoRequest(string Marcador, decimal Valor, string? Unidade, decimal? ReferenciaMin, decimal? ReferenciaMax);

public record ExameRequest(DateOnly Data, string? Laboratorio, string? Observacao, IReadOnlyList<ResultadoRequest> Resultados);

public record MarcadorResposta(string Slug, string Nome, string Categoria, string Unidade, string OQueE);

public record ResultadoResposta(
    int Id, string Marcador, string Nome, decimal Valor, string Unidade, decimal? ReferenciaMin, decimal? ReferenciaMax,
    StatusResultado Status, bool MuitoAlterado);

public record ExameResposta(int Id, DateOnly Data, string? Laboratorio, string? Observacao, IReadOnlyList<ResultadoResposta> Resultados);

public record ExamesResposta(IReadOnlyList<ExameResposta> Exames, DateOnly? ProximoCheckup, bool CheckupAtrasado, string Aviso);

public record PontoHistorico(DateOnly Data, decimal Valor, string Unidade, decimal? ReferenciaMin, decimal? ReferenciaMax, StatusResultado Status);

public record AlimentoSugerido(int Id, string Nome, double Quantidade, string Unidade);

public record OrientacaoResposta(
    string Marcador, string Nome, DateOnly Data, decimal Valor, string Unidade, StatusResultado Status, bool MuitoAlterado,
    string Texto, string? Nutriente, IReadOnlyList<AlimentoSugerido> Alimentos);

public record OrientacoesResposta(IReadOnlyList<OrientacaoResposta> Orientacoes, bool ProcurarMedico, string Aviso);

/// <summary>
/// Exames de sangue digitados à mão (sem leitura automática nem IA). O app compara com a faixa do
/// laboratório, mostra o histórico e liga com a alimentação por uma tabela fixa — nunca diagnóstico ou remédio.
/// </summary>
public static class ExamesEndpoints
{
    public const string AvisoGeral =
        "O Fôlego não faz diagnóstico nem indica remédio ou suplemento. Leve seus exames ao médico, que é quem interpreta os resultados.";

    public const string AvisoMuitoAlterado =
        "Há valor bem fora da faixa de referência. Procure seu médico o quanto antes para avaliar.";

    public static void MapExames(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/exames").WithTags("Exames").RequireAuthorization();
        grupo.MapGet("/marcadores", () => TypedResults.Ok(CatalogoMarcadores.Todos
            .Select(m => new MarcadorResposta(m.Slug, m.Nome, m.Categoria, m.Unidade, m.OQueE)).ToList()));
        grupo.MapGet("/", ListarAsync);
        grupo.MapPost("/", CriarAsync);
        grupo.MapGet("/{id:int}", ObterAsync);
        grupo.MapDelete("/{id:int}", ApagarAsync);
        grupo.MapGet("/marcadores/{slug}/historico", HistoricoAsync);
        grupo.MapGet("/orientacoes", OrientacoesAsync);
    }

    private static string Id(ClaimsPrincipal p, UserManager<Usuario> u) => u.GetUserId(p)!;

    private static ResultadoResposta ParaResposta(ResultadoExame r)
    {
        var a = RegrasExames.Avaliar(r.Valor, r.ReferenciaMin, r.ReferenciaMax);
        return new ResultadoResposta(r.Id, r.Marcador, CatalogoMarcadores.Buscar(r.Marcador)?.Nome ?? r.Marcador, r.Valor, r.Unidade,
            r.ReferenciaMin, r.ReferenciaMax, a.Status, a.MuitoAlterado);
    }

    private static ExameResposta ParaResposta(Exame e) =>
        new(e.Id, e.Data, e.Laboratorio, e.Observacao, e.Resultados.OrderBy(r => r.Marcador).Select(ParaResposta).ToList());

    private static async Task<Ok<ExamesResposta>> ListarAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, TimeProvider relogio, CancellationToken ct)
    {
        var exames = await db.Exames.AsNoTracking().Include(e => e.Resultados)
            .Where(e => e.UsuarioId == Id(principal, usuarios))
            .OrderByDescending(e => e.Data).ThenByDescending(e => e.Id)
            .ToListAsync(ct);

        var proximo = exames.Count == 0 ? (DateOnly?)null : exames[0].Data.AddMonths(RegrasExames.MesesEntreCheckups);
        return TypedResults.Ok(new ExamesResposta(exames.Select(ParaResposta).ToList(), proximo,
            proximo is { } p && p <= Calendario.Hoje(relogio), AvisoGeral));
    }

    private static async Task<Results<Created<ExameResposta>, ValidationProblem>> CriarAsync(
        ExameRequest req, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, TimeProvider relogio,
        CancellationToken ct)
    {
        var hoje = Calendario.Hoje(relogio);
        var erros = new Dictionary<string, string[]>();
        if (req.Data > hoje || req.Data < hoje.AddYears(-20))
            erros["data"] = ["Data do exame inválida."];
        if (req.Laboratorio?.Trim().Length > 100)
            erros["laboratorio"] = ["Use até 100 caracteres."];
        if (req.Observacao?.Trim().Length > 500)
            erros["observacao"] = ["Use até 500 caracteres."];
        if (req.Resultados is null || req.Resultados.Count is 0 or > 60)
            erros["resultados"] = ["Informe de 1 a 60 resultados."];
        else
        {
            for (var i = 0; i < req.Resultados.Count; i++)
            {
                var r = req.Resultados[i];
                if (CatalogoMarcadores.Buscar(r.Marcador ?? "") is null)
                    erros[$"resultados[{i}].marcador"] = ["Marcador não encontrado."];
                if (r.Valor is < 0 or > 1_000_000)
                    erros[$"resultados[{i}].valor"] = ["Valor inválido."];
                if (r.ReferenciaMin is < 0 || r.ReferenciaMax is < 0 || (r.ReferenciaMin is { } a && r.ReferenciaMax is { } b && a >= b))
                    erros[$"resultados[{i}].referencia"] = ["A faixa precisa ter o mínimo menor que o máximo."];
            }
            if (req.Resultados.GroupBy(r => r.Marcador).Any(g => g.Count() > 1))
                erros["resultados"] = ["Cada marcador aparece uma vez por exame."];
        }
        if (erros.Count > 0)
            return TypedResults.ValidationProblem(erros);

        var exame = new Exame
        {
            UsuarioId = Id(principal, usuarios),
            Data = req.Data,
            Laboratorio = string.IsNullOrWhiteSpace(req.Laboratorio) ? null : req.Laboratorio.Trim(),
            Observacao = string.IsNullOrWhiteSpace(req.Observacao) ? null : req.Observacao.Trim(),
            CriadoEm = relogio.GetUtcNow(),
            Resultados = req.Resultados!.Select(r => new ResultadoExame
            {
                Marcador = r.Marcador,
                Valor = r.Valor,
                Unidade = string.IsNullOrWhiteSpace(r.Unidade) ? CatalogoMarcadores.Buscar(r.Marcador)!.Unidade : r.Unidade.Trim(),
                ReferenciaMin = r.ReferenciaMin,
                ReferenciaMax = r.ReferenciaMax,
            }).ToList(),
        };
        db.Exames.Add(exame);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/exames/{exame.Id}", ParaResposta(exame));
    }

    private static async Task<Results<Ok<ExameResposta>, NotFound>> ObterAsync(
        int id, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, CancellationToken ct)
    {
        var exame = await db.Exames.AsNoTracking().Include(e => e.Resultados)
            .FirstOrDefaultAsync(e => e.Id == id && e.UsuarioId == Id(principal, usuarios), ct);
        return exame is null ? TypedResults.NotFound() : TypedResults.Ok(ParaResposta(exame));
    }

    private static async Task<Results<NoContent, NotFound>> ApagarAsync(
        int id, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, CancellationToken ct)
    {
        var apagados = await db.Exames.Where(e => e.Id == id && e.UsuarioId == Id(principal, usuarios)).ExecuteDeleteAsync(ct);
        return apagados == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    private static async Task<Results<Ok<List<PontoHistorico>>, NotFound>> HistoricoAsync(
        string slug, ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, CancellationToken ct)
    {
        if (CatalogoMarcadores.Buscar(slug) is null)
            return TypedResults.NotFound();

        var pontos = await db.ResultadosExames.AsNoTracking()
            .Where(r => r.Marcador == slug && r.Exame!.UsuarioId == Id(principal, usuarios))
            .OrderBy(r => r.Exame!.Data)
            .Select(r => new { r.Exame!.Data, r.Valor, r.Unidade, r.ReferenciaMin, r.ReferenciaMax })
            .ToListAsync(ct);

        return TypedResults.Ok(pontos.Select(p => new PontoHistorico(p.Data, p.Valor, p.Unidade, p.ReferenciaMin, p.ReferenciaMax,
            RegrasExames.Avaliar(p.Valor, p.ReferenciaMin, p.ReferenciaMax).Status)).ToList());
    }

    /// <summary>Para o resultado mais recente de cada marcador fora da faixa: orientação fixa e alimentos da TACO.</summary>
    private static async Task<Ok<OrientacoesResposta>> OrientacoesAsync(
        ClaimsPrincipal principal, UserManager<Usuario> usuarios, FolegoDbContext db, ServicoPlano planos, CancellationToken ct)
    {
        var usuarioId = Id(principal, usuarios);
        var perfil = await planos.PerfilAsync(usuarioId, ct);
        var restricoes = perfil is null
            ? RestricoesCardapio.Nenhuma
            : new RestricoesCardapio(perfil.Vegetariano, perfil.Vegano, perfil.SemLactose, perfil.SemGluten, perfil.Alergias);

        var resultados = await db.ResultadosExames.AsNoTracking()
            .Where(r => r.Exame!.UsuarioId == usuarioId)
            .Select(r => new { r.Marcador, r.Valor, r.Unidade, r.ReferenciaMin, r.ReferenciaMax, r.Exame!.Data, r.ExameId })
            .ToListAsync(ct);

        var orientacoes = new List<OrientacaoResposta>();
        foreach (var r in resultados.GroupBy(x => x.Marcador).Select(g => g.OrderByDescending(x => x.Data).ThenByDescending(x => x.ExameId).First()))
        {
            var marcador = CatalogoMarcadores.Buscar(r.Marcador);
            var avaliacao = RegrasExames.Avaliar(r.Valor, r.ReferenciaMin, r.ReferenciaMax);
            var orientacao = avaliacao.Status switch
            {
                StatusResultado.Abaixo => marcador?.SeBaixo,
                StatusResultado.Acima => marcador?.SeAlto,
                _ => null,
            };
            if (marcador is null || orientacao is null)
                continue;

            var alimentos = orientacao.Alimentos is { } n
                ? RegrasExames.AlimentosRicos(n, restricoes)
                    .Select(a => new AlimentoSugerido(a.Id, a.Nome, Math.Round(CatalogoMarcadores.Valor(a, n)!.Value, 1), CatalogoMarcadores.Unidade(n)))
                    .ToList()
                : [];

            orientacoes.Add(new OrientacaoResposta(marcador.Slug, marcador.Nome, r.Data, r.Valor, r.Unidade, avaliacao.Status,
                avaliacao.MuitoAlterado, avaliacao.MuitoAlterado ? $"{AvisoMuitoAlterado} {orientacao.Texto}" : orientacao.Texto,
                orientacao.Alimentos is { } nut ? CatalogoMarcadores.NomeNutriente(nut) : null, alimentos));
        }

        var procurarMedico = orientacoes.Any(o => o.MuitoAlterado);
        return TypedResults.Ok(new OrientacoesResposta(
            orientacoes.OrderByDescending(o => o.MuitoAlterado).ThenBy(o => o.Nome).ToList(),
            procurarMedico,
            procurarMedico ? $"{AvisoMuitoAlterado} {AvisoGeral}" : AvisoGeral));
    }
}
