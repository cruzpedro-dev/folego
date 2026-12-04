using Folego.Api.Nutricao;

namespace Folego.Api.Exames;

/// <summary>Nutriente da TACO usado para sugerir alimentos (tabela fixa exame → dieta).</summary>
public enum NutrienteTaco
{
    Ferro,
    Fibra,
    Calcio,
    Potassio,
    Magnesio,
    Zinco,
    VitaminaC,
}

/// <summary>O que o app diz quando o marcador está fora da faixa (hábitos e, se fizer sentido, alimentos).</summary>
public record Orientacao(string Texto, NutrienteTaco? Alimentos = null);

public record Marcador(
    string Slug,
    string Nome,
    string Categoria,
    string Unidade,
    string OQueE,
    Orientacao? SeBaixo,
    Orientacao? SeAlto);

/// <summary>
/// Marcadores de exame de sangue comuns, com explicação simples e a orientação fixa (sem IA). A faixa de referência
/// é sempre a do laboratório da pessoa (ela digita); o app não usa faixa genérica para julgar.
/// </summary>
public static class CatalogoMarcadores
{
    private const string Medico = "Converse com seu médico sobre esse resultado.";

    public static IReadOnlyList<Marcador> Todos { get; } =
    [
        new("hemoglobina", "Hemoglobina", "Hemograma", "g/dL",
            "Proteína dos glóbulos vermelhos que leva oxigênio pelo corpo.",
            new($"Inclua alimentos ricos em ferro e combine com uma fonte de vitamina C na mesma refeição (ajuda a absorver). {Medico}", NutrienteTaco.Ferro),
            new(Medico)),
        new("hematocrito", "Hematócrito", "Hemograma", "%",
            "Parte do sangue ocupada pelos glóbulos vermelhos.",
            new($"Hidrate-se bem e inclua alimentos ricos em ferro. {Medico}", NutrienteTaco.Ferro),
            new($"Pode subir com pouca água: hidrate-se bem. {Medico}")),
        new("ferritina", "Ferritina", "Ferro", "ng/mL",
            "Mostra o estoque de ferro do corpo.",
            new($"Inclua alimentos ricos em ferro e uma fonte de vitamina C na mesma refeição; evite café e chá logo depois das refeições. {Medico}", NutrienteTaco.Ferro),
            new(Medico)),
        new("ferro-serico", "Ferro sérico", "Ferro", "µg/dL",
            "Ferro circulando no sangue no momento do exame.",
            new($"Inclua alimentos ricos em ferro, com vitamina C junto. {Medico}", NutrienteTaco.Ferro),
            new(Medico)),
        new("glicose", "Glicose em jejum", "Glicemia", "mg/dL",
            "Açúcar no sangue depois de 8 horas sem comer.",
            new($"Não fique longos períodos sem comer e observe se sente tontura ou tremor. {Medico}"),
            new($"Prefira alimentos ricos em fibras, reduza açúcar e bebidas doces e mantenha os treinos. {Medico}", NutrienteTaco.Fibra)),
        new("hemoglobina-glicada", "Hemoglobina glicada (HbA1c)", "Glicemia", "%",
            "Média do açúcar no sangue dos últimos 2 a 3 meses.",
            null,
            new($"Prefira alimentos ricos em fibras, reduza açúcar e mantenha a atividade física. {Medico}", NutrienteTaco.Fibra)),
        new("colesterol-total", "Colesterol total", "Lipídios", "mg/dL",
            "Soma das gorduras do tipo colesterol no sangue.",
            null,
            new($"Aumente as fibras (aveia, feijão, frutas, legumes), troque frituras por assados e mantenha os treinos. {Medico}", NutrienteTaco.Fibra)),
        new("ldl", "LDL (colesterol \"ruim\")", "Lipídios", "mg/dL",
            "Colesterol que pode se acumular nas artérias.",
            null,
            new($"Aumente as fibras, prefira azeite e castanhas a gorduras de fritura e carnes gordas, e mantenha os treinos. {Medico}", NutrienteTaco.Fibra)),
        new("hdl", "HDL (colesterol \"bom\")", "Lipídios", "mg/dL",
            "Colesterol que ajuda a retirar o excesso das artérias.",
            new($"Atividade física regular e gorduras boas (azeite, castanhas, peixes) costumam ajudar. {Medico}"),
            null),
        new("triglicerideos", "Triglicerídeos", "Lipídios", "mg/dL",
            "Gordura no sangue, muito ligada a açúcar e álcool.",
            null,
            new($"Reduza açúcar, doces, bebidas alcoólicas e excesso de carboidratos refinados; aumente as fibras. {Medico}", NutrienteTaco.Fibra)),
        new("tsh", "TSH", "Tireoide", "µUI/mL",
            "Hormônio que regula a tireoide.",
            new(Medico),
            new(Medico)),
        new("vitamina-d", "Vitamina D (25-OH)", "Vitaminas", "ng/mL",
            "Vitamina ligada aos ossos e aos músculos; vem principalmente do sol.",
            new($"A principal fonte é o sol. Não tome suplemento por conta própria. {Medico}"),
            new(Medico)),
        new("vitamina-b12", "Vitamina B12", "Vitaminas", "pg/mL",
            "Vitamina importante para o sangue e os nervos; vem de alimentos de origem animal.",
            new($"Em dietas veganas ou vegetarianas a B12 costuma precisar de acompanhamento. Não tome suplemento por conta própria. {Medico}"),
            new(Medico)),
        new("creatinina", "Creatinina", "Rins", "mg/dL",
            "Ajuda a avaliar o funcionamento dos rins (também sobe com mais massa muscular).",
            new(Medico),
            new($"Hidrate-se bem e não use suplementos sem orientação. {Medico}")),
        new("ureia", "Ureia", "Rins", "mg/dL",
            "Resíduo do uso de proteínas, eliminado pelos rins.",
            new(Medico),
            new($"Hidrate-se bem. {Medico}")),
        new("tgo", "TGO (AST)", "Fígado", "U/L",
            "Enzima do fígado e dos músculos (treino pesado recente pode aumentar).",
            null,
            new($"Evite bebidas alcoólicas e conte ao médico se treinou pesado nos dias antes do exame. {Medico}")),
        new("tgp", "TGP (ALT)", "Fígado", "U/L",
            "Enzima mais específica do fígado.",
            null,
            new($"Evite bebidas alcoólicas e excesso de açúcar e gordura. {Medico}")),
        new("potassio", "Potássio", "Minerais", "mEq/L",
            "Mineral importante para músculos e coração.",
            new($"Frutas, legumes e feijões são boas fontes de potássio. {Medico}", NutrienteTaco.Potassio),
            new(Medico)),
    ];

    private static readonly Dictionary<string, Marcador> PorSlug = Todos.ToDictionary(m => m.Slug);

    public static Marcador? Buscar(string slug) => PorSlug.GetValueOrDefault(slug);

    /// <summary>Valor por 100 g do nutriente na TACO.</summary>
    public static double? Valor(Alimento a, NutrienteTaco n) => n switch
    {
        NutrienteTaco.Ferro => a.FerroMg,
        NutrienteTaco.Fibra => a.FibraG,
        NutrienteTaco.Calcio => a.CalcioMg,
        NutrienteTaco.Potassio => a.PotassioMg,
        NutrienteTaco.Magnesio => a.MagnesioMg,
        NutrienteTaco.Zinco => a.ZincoMg,
        NutrienteTaco.VitaminaC => a.VitaminaCMg,
        _ => null,
    };

    public static string NomeNutriente(NutrienteTaco n) => n switch
    {
        NutrienteTaco.Ferro => "ferro",
        NutrienteTaco.Fibra => "fibras",
        NutrienteTaco.Calcio => "cálcio",
        NutrienteTaco.Potassio => "potássio",
        NutrienteTaco.Magnesio => "magnésio",
        NutrienteTaco.Zinco => "zinco",
        NutrienteTaco.VitaminaC => "vitamina C",
        _ => n.ToString(),
    };

    public static string Unidade(NutrienteTaco n) => n == NutrienteTaco.Fibra ? "g" : "mg";
}
