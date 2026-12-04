using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Folego.Api.Nutricao;

/// <summary>Um alimento da TACO. Valores por 100 g; null = a TACO não analisou.</summary>
public record Alimento(
    int Id,
    string Nome,
    string Grupo,
    double? Kcal,
    double? ProteinaG,
    double? CarboidratoG,
    double? GorduraG,
    double? FibraG,
    double? SodioMg,
    double? CalcioMg,
    double? FerroMg,
    double? PotassioMg,
    double? MagnesioMg,
    double? ZincoMg,
    double? VitaminaCMg,
    double? ColesterolMg)
{
    /// <summary>Tem energia e os três macronutrientes (dá para somar no diário).</summary>
    public bool Completo => Kcal is not null && ProteinaG is not null && CarboidratoG is not null && GorduraG is not null;
}

/// <summary>
/// Tabela TACO (4ª edição, NEPA/UNICAMP), convertida por <c>ferramentas/taco_para_json.py</c> e embutida na API.
/// Os alimentos sem energia ou macros na TACO ficam fora da busca e do diário.
/// </summary>
public static class CatalogoAlimentos
{
    public const string Fonte =
        "TACO - Tabela Brasileira de Composição de Alimentos, 4ª edição revisada e ampliada. NEPA/UNICAMP, 2011.";

    private sealed record Arquivo(string Fonte, List<Alimento> Alimentos);

    private static readonly Lazy<(IReadOnlyList<Alimento> Todos, Dictionary<int, Alimento> PorId, string[] Normalizados)> Dados =
        new(Carregar);

    public static IReadOnlyList<Alimento> Todos => Dados.Value.Todos;

    public static Alimento? Buscar(int id) => Dados.Value.PorId.GetValueOrDefault(id);

    private static (IReadOnlyList<Alimento>, Dictionary<int, Alimento>, string[]) Carregar()
    {
        using var stream = typeof(CatalogoAlimentos).Assembly.GetManifestResourceStream("Folego.Api.Nutricao.Dados.taco.json")
            ?? throw new InvalidOperationException("taco.json não está embutido na API.");
        var arquivo = JsonSerializer.Deserialize<Arquivo>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("taco.json vazio.");

        var completos = arquivo.Alimentos.Where(a => a.Completo).ToList();
        return (completos, completos.ToDictionary(a => a.Id), completos.Select(a => Normalizar(a.Nome)).ToArray());
    }

    /// <summary>
    /// Busca por palavras, sem acento e sem diferenciar maiúsculas ("feijao cozido" acha "Feijão, carioca, cozido").
    /// Todas as palavras precisam aparecer; vem primeiro quem começa com a primeira palavra e tem nome mais curto.
    /// </summary>
    public static IReadOnlyList<Alimento> Pesquisar(string? busca, int limite = 20)
    {
        var termos = Normalizar(busca ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (termos.Length == 0)
            return [];

        var (todos, _, normalizados) = Dados.Value;
        return Enumerable.Range(0, todos.Count)
            .Where(i => termos.All(t => ContemPalavraQueComeca(normalizados[i], t)))
            .OrderByDescending(i => normalizados[i].StartsWith(termos[0], StringComparison.Ordinal))
            .ThenBy(i => normalizados[i].Length)
            .Take(Math.Clamp(limite, 1, 50))
            .Select(i => todos[i])
            .ToList();
    }

    private static bool ContemPalavraQueComeca(string texto, string termo)
    {
        for (var i = texto.IndexOf(termo, StringComparison.Ordinal); i >= 0; i = texto.IndexOf(termo, i + 1, StringComparison.Ordinal))
        {
            if (i == 0 || texto[i - 1] == ' ')
                return true;
        }
        return false;
    }

    /// <summary>"Feijão, carioca" → "feijao carioca".</summary>
    public static string Normalizar(string texto)
    {
        var sb = new StringBuilder(texto.Length);
        foreach (var c in texto.Normalize(NormalizationForm.FormD))
        {
            var categoria = CharUnicodeInfo.GetUnicodeCategory(c);
            if (categoria == UnicodeCategory.NonSpacingMark)
                continue;
            sb.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        }
        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
