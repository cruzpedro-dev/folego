namespace Folego.Api.Nutricao;

public enum CategoriaReceita
{
    CafeDaManha,
    Lanche,
    PratoPrincipal,
    Doce,
}

/// <summary>Ingrediente: com id da TACO entra na conta; sem id (sal, temperos, água) é só texto.</summary>
public record Ingrediente(int? AlimentoId, decimal Gramas, string Medida);

public record Receita(
    string Slug,
    string Nome,
    CategoriaReceita Categoria,
    int Porcoes,
    int TempoMinutos,
    IReadOnlyList<Ingrediente> Ingredientes,
    IReadOnlyList<string> Preparo,
    string Dica)
{
    /// <summary>Nutrientes de uma porção (soma dos ingredientes da TACO ÷ porções).</summary>
    public Nutrientes PorPorcao()
    {
        var total = Nutrientes.Somar(Ingredientes
            .Where(i => i.AlimentoId is not null)
            .Select(i => Nutrientes.De(CatalogoAlimentos.Buscar(i.AlimentoId!.Value)!, i.Gramas)));
        var p = (double)Porcoes;
        return new Nutrientes(total.Kcal / p, total.ProteinaG / p, total.CarboidratoG / p, total.GorduraG / p, total.FibraG / p, total.SodioMg / p);
    }

    public IEnumerable<Alimento> Alimentos =>
        Ingredientes.Where(i => i.AlimentoId is not null).Select(i => CatalogoAlimentos.Buscar(i.AlimentoId!.Value)!);
}

/// <summary>
/// Receitas fit do Fôlego: banco fixo, escrito para o app, com ingredientes da TACO (os nutrientes são calculados).
/// Os ids estão comentados com o nome na TACO.
/// </summary>
public static class CatalogoReceitas
{
    private static Ingrediente I(int id, decimal gramas, string medida) => new(id, gramas, medida);

    private static Ingrediente Texto(string medida) => new(null, 0, medida);

    public static IReadOnlyList<Receita> Todas { get; } =
    [
        new("cookie-fit-banana-aveia", "Cookie fit de banana e aveia", CategoriaReceita.Doce, 4, 25,
            [
                I(182, 180, "2 bananas-prata bem maduras"), // Banana, prata, crua
                I(7, 120, "1 e 1/2 xícara de aveia em flocos"), // Aveia, flocos, crua
                I(489, 50, "1 ovo"), // Ovo, de galinha, inteiro, cru
                I(498, 30, "30 g de chocolate meio amargo picado"), // Chocolate, meio amargo
                Texto("Canela a gosto"),
            ],
            ["Amasse as bananas com um garfo até virar um purê.",
             "Misture o ovo, a aveia, a canela e o chocolate picado.",
             "Faça 8 bolinhas, achate numa assadeira untada ou com papel-manteiga.",
             "Asse a 180 °C por cerca de 15 minutos, até dourar por baixo."],
            "Quanto mais madura a banana, mais doce fica o cookie, sem precisar de açúcar."),

        new("panqueca-de-banana", "Panqueca de banana", CategoriaReceita.CafeDaManha, 1, 10,
            [
                I(182, 90, "1 banana-prata"), // Banana, prata, crua
                I(489, 100, "2 ovos"), // Ovo, de galinha, inteiro, cru
                I(7, 30, "3 colheres (sopa) de aveia em flocos"), // Aveia, flocos, crua
                Texto("Canela a gosto"),
            ],
            ["Bata (ou amasse bem) a banana com os ovos e a aveia.",
             "Aqueça uma frigideira antiaderente em fogo baixo.",
             "Despeje a massa em porções pequenas e vire quando a borda firmar."],
            "Fogo baixo é o segredo: a panqueca cozinha por dentro sem queimar."),

        new("omelete-de-legumes", "Omelete de legumes", CategoriaReceita.CafeDaManha, 1, 10,
            [
                I(489, 150, "3 ovos"), // Ovo, de galinha, inteiro, cru
                I(157, 60, "1/2 tomate picado"), // Tomate, com semente, cru
                I(107, 30, "2 colheres (sopa) de cebola picada"), // Cebola, crua
                I(119, 30, "1 punhado de espinafre"), // Espinafre, Nova Zelândia, cru
                I(461, 30, "1 fatia de queijo minas frescal"), // Queijo, minas, frescal
                Texto("Sal e pimenta a gosto"),
            ],
            ["Bata os ovos com sal e pimenta.",
             "Refogue a cebola, o tomate e o espinafre numa frigideira antiaderente.",
             "Despeje os ovos, espalhe o queijo e tampe em fogo baixo até firmar."],
            "Dá para trocar os legumes pelo que tiver na geladeira."),

        new("crepioca", "Crepioca", CategoriaReceita.CafeDaManha, 1, 5,
            [
                I(489, 50, "1 ovo"), // Ovo, de galinha, inteiro, cru
                I(124, 30, "2 colheres (sopa) de goma de tapioca"), // Fécula, de mandioca
                I(461, 30, "1 fatia de queijo minas para rechear"), // Queijo, minas, frescal
                Texto("Sal a gosto"),
            ],
            ["Misture o ovo com a goma de tapioca e uma pitada de sal.",
             "Espalhe numa frigideira antiaderente aquecida.",
             "Vire, recheie com o queijo e dobre ao meio."],
            "Sem glúten: a goma de tapioca vem da mandioca."),

        new("overnight-oats", "Aveia de geladeira com morango", CategoriaReceita.CafeDaManha, 1, 5,
            [
                I(7, 40, "4 colheres (sopa) de aveia em flocos"), // Aveia, flocos, crua
                I(448, 170, "1 pote de iogurte natural"), // Iogurte, natural
                I(239, 100, "6 morangos picados"), // Morango, cru
                I(507, 10, "1 colher (chá) de mel"), // Mel, de abelha
            ],
            ["Misture a aveia com o iogurte num pote com tampa.",
             "Cubra com os morangos e o mel.",
             "Deixe na geladeira de um dia para o outro."],
            "Faz na noite anterior e o café da manhã fica pronto."),

        new("vitamina-banana-aveia-soja", "Vitamina de banana com aveia", CategoriaReceita.Lanche, 1, 5,
            [
                I(582, 250, "1 copo (250 ml) de bebida de soja"), // Soja, extrato solúvel, natural, fluido
                I(182, 90, "1 banana-prata"), // Banana, prata, crua
                I(7, 20, "2 colheres (sopa) de aveia"), // Aveia, flocos, crua
                Texto("Gelo e canela a gosto"),
            ],
            ["Bata tudo no liquidificador.", "Sirva gelado."],
            "Sem lactose e sem nada de origem animal."),

        new("frango-com-batata-doce", "Frango com batata-doce e brócolis", CategoriaReceita.PratoPrincipal, 1, 30,
            [
                I(410, 150, "1 filé de peito de frango (150 g)"), // Frango, peito, sem pele, grelhado
                I(88, 200, "1 batata-doce média"), // Batata, doce, cozida
                I(100, 100, "1 xícara de brócolis"), // Brócolis, cozido
                I(260, 5, "1 colher (chá) de azeite"), // Azeite, de oliva, extra virgem
                Texto("Alho, limão, sal e ervas a gosto"),
            ],
            ["Tempere o frango com alho, limão, sal e ervas e grelhe.",
             "Cozinhe a batata-doce em cubos até ficar macia.",
             "Cozinhe o brócolis no vapor por 5 minutos.",
             "Monte o prato e regue com o azeite."],
            "Faça em quantidade e guarde em potes para a semana."),

        new("peixe-assado-com-legumes", "Peixe assado com batata e tomate", CategoriaReceita.PratoPrincipal, 1, 35,
            [
                I(301, 150, "1 filé de merluza (150 g)"), // Merluza, filé, assado
                I(91, 150, "1 batata média em rodelas"), // Batata, inglesa, cozida
                I(157, 60, "1/2 tomate em rodelas"), // Tomate, com semente, cru
                I(107, 30, "1/4 de cebola em rodelas"), // Cebola, crua
                I(260, 5, "1 colher (chá) de azeite"), // Azeite, de oliva, extra virgem
                I(219, 10, "Suco de 1/2 limão"), // Limão, galego, suco
                Texto("Sal e salsinha a gosto"),
            ],
            ["Forre uma assadeira com a batata, a cebola e o tomate.",
             "Coloque o peixe temperado com limão e sal por cima.",
             "Regue com o azeite, cubra com papel-alumínio e asse a 200 °C por 25 minutos."],
            "Tire o papel-alumínio nos últimos 5 minutos para dourar."),

        new("salada-de-atum", "Salada de atum com milho", CategoriaReceita.PratoPrincipal, 1, 10,
            [
                I(277, 60, "1/2 lata de atum, escorrido"), // Atum, conserva em óleo
                I(78, 50, "Folhas de alface à vontade"), // Alface, crespa, crua
                I(157, 80, "1 tomate pequeno"), // Tomate, com semente, cru
                I(45, 40, "2 colheres (sopa) de milho"), // Milho, verde, enlatado, drenado
                I(110, 40, "1/2 cenoura ralada"), // Cenoura, crua
                I(260, 5, "1 colher (chá) de azeite"), // Azeite, de oliva, extra virgem
            ],
            ["Lave e rasgue as folhas.", "Junte o tomate, a cenoura, o milho e o atum.", "Tempere com azeite, limão e sal."],
            "Escorra bem o óleo do atum para não somar gordura à toa."),

        new("abobora-com-carne-moida", "Abóbora com carne moída", CategoriaReceita.PratoPrincipal, 1, 30,
            [
                I(64, 200, "2 xícaras de abóbora cabotiá em cubos"), // Abóbora, cabotian, cozida
                I(326, 120, "120 g de carne moída (acém)"), // Carne, bovina, acém, moído, cozido
                I(107, 30, "1/4 de cebola picada"), // Cebola, crua
                I(82, 5, "1 dente de alho"), // Alho, cru
                I(153, 5, "Salsinha picada"), // Salsa, crua
                Texto("Sal a gosto"),
            ],
            ["Cozinhe a abóbora até ficar macia.",
             "Refogue a cebola e o alho, junte a carne e deixe dourar.",
             "Misture a abóbora, acerte o sal e finalize com salsinha."],
            "A abóbora engrossa o refogado e dá volume com poucas calorias."),

        new("arroz-integral-lentilha-legumes", "Arroz integral com lentilha e legumes", CategoriaReceita.PratoPrincipal, 1, 15,
            [
                I(1, 150, "1 xícara de arroz integral cozido"), // Arroz, integral, cozido
                I(577, 120, "1/2 xícara de lentilha cozida"), // Lentilha, cozida
                I(109, 80, "1/2 cenoura em cubos"), // Cenoura, cozida
                I(70, 80, "1/2 abobrinha em cubos"), // Abobrinha, italiana, cozida
                I(107, 30, "1/4 de cebola"), // Cebola, crua
                I(260, 5, "1 colher (chá) de azeite"), // Azeite, de oliva, extra virgem
            ],
            ["Refogue a cebola no azeite.", "Junte a cenoura e a abobrinha e cozinhe até ficarem macias.",
             "Misture o arroz e a lentilha já cozidos e aqueça."],
            "Arroz com lentilha (ou feijão) forma uma proteína completa, ótima para quem não come carne."),

        new("tofu-mexido", "Tofu mexido com legumes", CategoriaReceita.PratoPrincipal, 1, 10,
            [
                I(584, 150, "150 g de tofu"), // Soja, queijo (tofu)
                I(157, 60, "1/2 tomate"), // Tomate, com semente, cru
                I(107, 30, "1/4 de cebola"), // Cebola, crua
                I(119, 30, "1 punhado de espinafre"), // Espinafre, Nova Zelândia, cru
                I(260, 5, "1 colher (chá) de azeite"), // Azeite, de oliva, extra virgem
                Texto("Cúrcuma, sal e pimenta a gosto"),
            ],
            ["Esfarele o tofu com um garfo.", "Refogue a cebola e o tomate no azeite.",
             "Junte o tofu, a cúrcuma e o espinafre e mexa até aquecer."],
            "A cúrcuma deixa amarelinho, com cara de ovo mexido."),

        new("salada-de-grao-de-bico", "Salada de grão-de-bico", CategoriaReceita.PratoPrincipal, 1, 15,
            [
                I(575, 60, "1/3 de xícara de grão-de-bico cru (rende cerca de 150 g cozido)"), // Grão-de-bico, cru
                I(157, 80, "1 tomate pequeno"), // Tomate, com semente, cru
                I(142, 60, "1/2 pepino"), // Pepino, cru
                I(107, 20, "Cebola roxa a gosto"), // Cebola, crua
                I(153, 5, "Salsinha"), // Salsa, crua
                I(260, 10, "2 colheres (chá) de azeite"), // Azeite, de oliva, extra virgem
                I(219, 15, "Suco de 1 limão"), // Limão, galego, suco
            ],
            ["Deixe o grão-de-bico de molho por 8 horas e cozinhe até ficar macio.",
             "Pique tomate, pepino, cebola e salsinha.",
             "Misture tudo e tempere com azeite, limão e sal."],
            "Cozinhe uma panela cheia de grão-de-bico e congele em porções."),

        new("mousse-de-iogurte-e-morango", "Mousse de iogurte com morango", CategoriaReceita.Doce, 1, 5,
            [
                I(449, 170, "1 pote de iogurte natural desnatado"), // Iogurte, natural, desnatado
                I(239, 100, "6 morangos"), // Morango, cru
                I(507, 10, "1 colher (chá) de mel"), // Mel, de abelha
            ],
            ["Bata o iogurte com metade dos morangos e o mel.", "Sirva com o resto dos morangos picados por cima."],
            "Fica mais firme se for para o congelador por 30 minutos."),

        new("banana-assada-com-canela", "Banana assada com canela", CategoriaReceita.Doce, 1, 15,
            [
                I(182, 90, "1 banana-prata"), // Banana, prata, crua
                I(7, 10, "1 colher (sopa) de aveia"), // Aveia, flocos, crua
                Texto("Canela a gosto"),
            ],
            ["Corte a banana ao meio no comprimento.", "Polvilhe canela e aveia.", "Asse a 200 °C por 10 a 15 minutos."],
            "Sobremesa quentinha sem açúcar."),

        new("pipoca-caseira", "Pipoca de panela", CategoriaReceita.Lanche, 1, 5,
            [
                I(61, 25, "25 g de pipoca pronta (cerca de 3 copos)"), // Pipoca, com óleo de soja, sem sal
                Texto("Sal e páprica a gosto"),
            ],
            ["Estoure o milho com um fio de óleo em panela tampada.", "Tempere com uma pitada de sal ou páprica."],
            "Feita em casa tem muito menos sal e gordura que a de micro-ondas."),
    ];

    private static readonly Dictionary<string, Receita> PorSlug = Todas.ToDictionary(r => r.Slug);

    public static Receita? Buscar(string slug) => PorSlug.GetValueOrDefault(slug);

    public static string NomeCategoria(CategoriaReceita c) => c switch
    {
        CategoriaReceita.CafeDaManha => "Café da manhã",
        CategoriaReceita.Lanche => "Lanche",
        CategoriaReceita.PratoPrincipal => "Prato principal",
        CategoriaReceita.Doce => "Doce",
        _ => c.ToString(),
    };

    /// <summary>A receita serve para essas restrições? (todos os ingredientes da TACO precisam passar)</summary>
    public static bool Permitida(Receita r, RestricoesCardapio restricoes)
    {
        var alergias = (restricoes.Alergias ?? "")
            .Split([',', ';', '/', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(CatalogoAlimentos.Normalizar)
            .Where(a => a.Length >= 3)
            .ToList();
        return r.Alimentos.All(a => GeradorCardapio.Permitido(a, restricoes, alergias));
    }
}
