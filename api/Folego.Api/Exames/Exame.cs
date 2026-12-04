using Folego.Api.Data;
using Folego.Api.Nutricao;

namespace Folego.Api.Exames;

/// <summary>Um exame de sangue (uma coleta), com vários resultados.</summary>
public class Exame
{
    public int Id { get; set; }

    public required string UsuarioId { get; set; }

    public Usuario? Usuario { get; set; }

    public DateOnly Data { get; set; }

    public string? Laboratorio { get; set; }

    public string? Observacao { get; set; }

    public DateTimeOffset CriadoEm { get; set; }

    public List<ResultadoExame> Resultados { get; set; } = [];
}

/// <summary>Um valor do exame, com a faixa de referência do próprio laboratório (quando informada).</summary>
public class ResultadoExame
{
    public int Id { get; set; }

    public int ExameId { get; set; }

    public Exame? Exame { get; set; }

    public required string Marcador { get; set; }

    public decimal Valor { get; set; }

    public required string Unidade { get; set; }

    public decimal? ReferenciaMin { get; set; }

    public decimal? ReferenciaMax { get; set; }
}

public enum StatusResultado
{
    SemReferencia,
    Abaixo,
    Normal,
    Acima,
}

public record Avaliacao(StatusResultado Status, bool MuitoAlterado);

/// <summary>Regras dos resultados: status pela faixa do laboratório e alimentos para a orientação.</summary>
public static class RegrasExames
{
    public const int MesesEntreCheckups = 12;

    /// <summary>
    /// Compara com a faixa do laboratório. "Muito alterado" = mais de uma largura de faixa fora dela (ou, com faixa de um
    /// lado só, mais de 50% além do limite) → aviso para procurar o médico logo.
    /// </summary>
    public static Avaliacao Avaliar(decimal valor, decimal? min, decimal? max)
    {
        if (min is null && max is null)
            return new(StatusResultado.SemReferencia, false);

        var largura = min is { } a && max is { } b ? b - a : (decimal?)null;

        if (min is { } minimo && valor < minimo)
        {
            var limite = largura is { } l ? minimo - l : minimo * 0.5m;
            return new(StatusResultado.Abaixo, valor < limite);
        }

        if (max is { } maximo && valor > maximo)
        {
            var limite = largura is { } l ? maximo + l : maximo * 1.5m;
            return new(StatusResultado.Acima, valor > limite);
        }

        return new(StatusResultado.Normal, false);
    }

    /// <summary>
    /// Os alimentos da TACO com mais desse nutriente por 100 g, respeitando restrições. Tira o que não se come assim
    /// (carnes, peixes e leguminosas crus; produtos em pó) para a lista fazer sentido no prato.
    /// </summary>
    public static IReadOnlyList<Alimento> AlimentosRicos(NutrienteTaco nutriente, RestricoesCardapio restricoes, int quantidade = 6)
    {
        var alergias = (restricoes.Alergias ?? "")
            .Split([',', ';', '/', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(CatalogoAlimentos.Normalizar).Where(a => a.Length >= 3).ToList();

        return CatalogoAlimentos.Todos
            .Where(a => CatalogoMarcadores.Valor(a, nutriente) is > 0)
            .Where(a =>
            {
                var nome = CatalogoAlimentos.Normalizar(a.Nome);
                var cru = nome.Split(' ').Contains("cru") || nome.Split(' ').Contains("crua");
                var precisaCozinhar = a.Grupo is "Carnes e derivados" or "Pescados e frutos do mar" or "Leguminosas e derivados" or "Cereais e derivados";
                return !(cru && precisaCozinhar) && !nome.Contains(" po") && a.Grupo != "Miscelâneas";
            })
            .Where(a => GeradorCardapio.Permitido(a, restricoes, alergias))
            .OrderByDescending(a => CatalogoMarcadores.Valor(a, nutriente))
            .Take(quantidade)
            .ToList();
    }
}
