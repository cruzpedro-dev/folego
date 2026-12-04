namespace Folego.Api.Nutricao;

public record RestricoesCardapio(bool Vegetariano, bool Vegano, bool SemLactose, bool SemGluten, string? Alergias)
{
    public static readonly RestricoesCardapio Nenhuma = new(false, false, false, false, null);
}

public record ItemCardapio(Alimento Alimento, decimal Gramas, Nutrientes Nutrientes);

public record RefeicaoCardapio(Refeicao Refeicao, int MetaKcal, IReadOnlyList<ItemCardapio> Itens)
{
    public Nutrientes Totais => Nutrientes.Somar(Itens.Select(i => i.Nutrientes));
}

/// <summary>
/// Sugestão de cardápio do dia, sem IA: cada refeição tem "partes" (carboidrato, proteína, fruta…) com opções
/// escolhidas à mão na TACO. A opção varia com o dia; as porções das partes "ajustáveis" crescem ou diminuem para
/// chegar perto da meta de calorias da refeição. Restrições e alergias tiram opções.
/// </summary>
public static class GeradorCardapio
{
    /// <summary>Uma opção: alimento da TACO e porção-base em gramas.</summary>
    private sealed record Opcao(int AlimentoId, int Gramas);

    /// <summary>
    /// Uma parte da refeição. Ajustável = a porção muda para bater as calorias, até <paramref name="FatorMaximo"/>
    /// vezes a porção-base (proteína e fruta crescem pouco; quem absorve o resto é o carboidrato).
    /// </summary>
    private sealed record Parte(string Nome, bool Ajustavel, Opcao[] Opcoes, double FatorMaximo = 2.5);

    private static readonly Dictionary<Refeicao, double> Divisao = new()
    {
        [Refeicao.CafeDaManha] = 0.25,
        [Refeicao.Almoco] = 0.35,
        [Refeicao.Lanche] = 0.10,
        [Refeicao.Jantar] = 0.25,
        [Refeicao.Ceia] = 0.05,
    };

    // Ids da TACO (ver ferramentas/taco_para_json.py). A ordem é a ordem do rodízio.
    private static readonly Parte[] Cafe =
    [
        new("carboidrato", true, [new(53, 50), new(52, 50), new(533, 100), new(7, 30), new(551, 50)]),
        new("proteína", false, [new(488, 100), new(461, 30), new(449, 170), new(584, 100)]),
        new("fruta", false, [new(182, 90), new(226, 150), new(222, 130), new(239, 150)]),
    ];

    private static readonly Parte[] PratoPrincipal =
    [
        new("carboidrato", true, [new(3, 150), new(1, 150), new(88, 150), new(129, 120)]),
        new("leguminosa", false, [new(561, 100), new(567, 100), new(577, 100)]),
        new("proteína", true, [new(410, 120), new(377, 120), new(301, 150), new(318, 120), new(488, 100), new(584, 150)], 1.5),
        new("legumes", false, [new(100, 80), new(109, 80), new(157, 80), new(70, 80), new(97, 80)]),
        new("salada", false, [new(78, 40)]),
    ];

    private static readonly Parte[] Lanche =
    [
        new("fruta", true, [new(182, 90), new(222, 130), new(256, 120), new(243, 130)], 2),
        new("complemento", true, [new(449, 170), new(589, 15), new(557, 20)], 1.5),
    ];

    private static readonly Parte[] Ceia =
    [
        new("leve", true, [new(449, 170), new(226, 150), new(239, 150)], 1.5),
    ];

    private static Parte[] Partes(Refeicao r) => r switch
    {
        Refeicao.CafeDaManha => Cafe,
        Refeicao.Almoco or Refeicao.Jantar => PratoPrincipal,
        Refeicao.Lanche => Lanche,
        _ => Ceia,
    };

    /// <summary>Todos os ids usados (para o teste conferir que existem na TACO).</summary>
    public static IEnumerable<int> IdsUsados =>
        new[] { Cafe, PratoPrincipal, Lanche, Ceia }.SelectMany(p => p).SelectMany(p => p.Opcoes).Select(o => o.AlimentoId).Distinct();

    public static IReadOnlyList<RefeicaoCardapio> Gerar(int metaKcal, DateOnly data, RestricoesCardapio restricoes)
    {
        var alergias = (restricoes.Alergias ?? "")
            .Split([',', ';', '/', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(CatalogoAlimentos.Normalizar)
            .Where(a => a.Length >= 3)
            .ToList();

        return Enum.GetValues<Refeicao>().Select(refeicao =>
        {
            var meta = (int)Math.Round(metaKcal * Divisao[refeicao]);
            // O jantar começa o rodízio em outro ponto para não repetir o almoço.
            var deslocamento = data.DayNumber + (refeicao == Refeicao.Jantar ? 1 : 0);

            var escolhidos = Partes(refeicao)
                .Select(parte =>
                {
                    var permitidas = parte.Opcoes
                        .Select(o => (Opcao: o, Alimento: CatalogoAlimentos.Buscar(o.AlimentoId)))
                        .Where(x => x.Alimento is not null && Permitido(x.Alimento, restricoes, alergias))
                        .ToList();
                    if (permitidas.Count == 0)
                        return default((Parte, Opcao, Alimento)?);
                    var (opcao, alimento) = permitidas[deslocamento % permitidas.Count];
                    return (parte, opcao, alimento!);
                })
                .OfType<(Parte Parte, Opcao Opcao, Alimento Alimento)>()
                .ToList();

            var fatores = CalcularFatores(escolhidos.Select(e => (e.Parte, Kcal: (e.Alimento.Kcal ?? 0) * e.Opcao.Gramas / 100)).ToList(), meta);

            var itens = escolhidos.Select((e, i) =>
            {
                var gramas = e.Parte.Ajustavel ? Math.Max(10, Math.Round(e.Opcao.Gramas * fatores[i] / 5) * 5) : e.Opcao.Gramas;
                return new ItemCardapio(e.Alimento, (decimal)gramas, Nutrientes.De(e.Alimento, (decimal)gramas));
            }).ToList();

            return new RefeicaoCardapio(refeicao, meta, itens);
        }).ToList();
    }

    /// <summary>
    /// Fator de cada parte para chegar na meta: todas as ajustáveis crescem juntas; a que bate no seu limite
    /// para ali e o resto das calorias vai para as outras. Nunca menos que metade da porção-base.
    /// </summary>
    private static double[] CalcularFatores(IReadOnlyList<(Parte Parte, double Kcal)> partes, int meta)
    {
        var fatores = partes.Select(_ => 1.0).ToArray();
        var livres = Enumerable.Range(0, partes.Count).Where(i => partes[i].Parte.Ajustavel).ToHashSet();
        var fixas = Enumerable.Range(0, partes.Count).Where(i => !livres.Contains(i)).Sum(i => partes[i].Kcal);

        while (livres.Count > 0)
        {
            var kcalLivres = livres.Sum(i => partes[i].Kcal);
            if (kcalLivres <= 0)
                break;
            var fator = Math.Max(0.5, (meta - fixas) / kcalLivres);
            var estouradas = livres.Where(i => fator > partes[i].Parte.FatorMaximo).ToList();
            if (estouradas.Count == 0)
            {
                foreach (var i in livres)
                    fatores[i] = fator;
                break;
            }
            foreach (var i in estouradas)
            {
                fatores[i] = partes[i].Parte.FatorMaximo;
                fixas += partes[i].Kcal * fatores[i];
                livres.Remove(i);
            }
        }

        return fatores;
    }

    /// <summary>O alimento respeita as restrições e as alergias?</summary>
    public static bool Permitido(Alimento a, RestricoesCardapio r, IReadOnlyList<string> alergiasNormalizadas)
    {
        var nome = CatalogoAlimentos.Normalizar(a.Nome);
        var palavras = nome.Split(' ');
        var carneOuPeixe = a.Grupo is "Carnes e derivados" or "Pescados e frutos do mar";
        var laticinio = a.Grupo == "Leite e derivados" || palavras.Contains("manteiga") || palavras.Contains("queijo") && !nome.Contains("tofu");
        var ovo = a.Grupo == "Ovos e derivados";
        var gluten = palavras.Any(p => p is "trigo" or "aveia" or "cevada" or "centeio" or "macarrao" or "pao");

        if ((r.Vegetariano || r.Vegano) && carneOuPeixe)
            return false;
        if (r.Vegano && (laticinio || ovo))
            return false;
        if (r.SemLactose && laticinio)
            return false;
        if (r.SemGluten && gluten)
            return false;
        return !alergiasNormalizadas.Any(alergia => nome.Contains(alergia));
    }
}
