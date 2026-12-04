using Folego.Api.Perfis;

namespace Folego.Api.Treinos;

public record ItemGerado(string ExercicioSlug, int Series, int RepsMin, int RepsMax, int DescansoSeg);

public record FichaGerada(string Letra, string Nome, IReadOnlyList<ItemGerado> Itens);

public record TreinoGerado(string Nome, string Descricao, IReadOnlyList<FichaGerada> Fichas);

/// <summary>
/// Monta a divisão de treino pelos dias de academia por semana e as séries/repetições pelo objetivo.
/// As fichas são fixas (escolhidas à mão); o objetivo muda só o volume, as repetições e o descanso.
/// </summary>
public static class GeradorTreino
{
    public const int DiasMinimos = 1;
    public const int DiasMaximos = 7;

    // --- Fichas (ordem dos exercícios = ordem na academia: compostos primeiro) ---

    private static readonly string[] CorpoInteiroA =
        ["agachamento-livre", "supino-reto-barra", "remada-curvada-barra", "desenvolvimento-halteres",
         "levantamento-terra-romeno", "rosca-direta-barra", "prancha"];

    private static readonly string[] CorpoInteiroB =
        ["leg-press", "supino-inclinado-halteres", "puxada-frente", "elevacao-lateral",
         "mesa-flexora", "triceps-polia", "abdominal-crunch"];

    private static readonly string[] Empurrar =
        ["supino-reto-barra", "supino-inclinado-halteres", "desenvolvimento-halteres", "elevacao-lateral",
         "crossover-polia", "triceps-polia", "triceps-frances-halter"];

    private static readonly string[] Puxar =
        ["puxada-frente", "remada-curvada-barra", "remada-baixa-polia", "face-pull",
         "rosca-direta-barra", "rosca-martelo", "encolhimento-halteres"];

    private static readonly string[] Pernas =
        ["agachamento-livre", "leg-press", "levantamento-terra-romeno", "cadeira-extensora",
         "mesa-flexora", "panturrilha-em-pe", "prancha"];

    private static readonly string[] Superior1 =
        ["supino-reto-barra", "remada-curvada-barra", "desenvolvimento-halteres", "puxada-frente",
         "rosca-direta-barra", "triceps-polia"];

    private static readonly string[] Inferior1 =
        ["agachamento-livre", "levantamento-terra-romeno", "leg-press", "mesa-flexora",
         "panturrilha-em-pe", "prancha"];

    private static readonly string[] Superior2 =
        ["supino-inclinado-halteres", "remada-unilateral-halter", "desenvolvimento-maquina",
         "pulldown-bracos-estendidos", "elevacao-lateral", "rosca-alternada-halteres", "triceps-frances-halter"];

    private static readonly string[] Inferior2 =
        ["agachamento-bulgaro", "elevacao-pelvica", "cadeira-extensora", "cadeira-flexora",
         "panturrilha-sentado", "elevacao-de-pernas"];

    public static TreinoGerado Gerar(int diasPorSemana, Objetivo objetivo)
    {
        if (diasPorSemana is < DiasMinimos or > DiasMaximos)
            throw new ArgumentOutOfRangeException(nameof(diasPorSemana), "Dias por semana devem ficar entre 1 e 7.");

        (string nome, string descricao, (string nome, string[] slugs)[] fichas) = diasPorSemana switch
        {
            1 => ("Corpo inteiro", "Um treino que passa por todos os grupos musculares.",
                new[] { ("Corpo inteiro", CorpoInteiroA) }),
            2 => ("Corpo inteiro AB", "Dois treinos de corpo inteiro, alternando A e B.",
                new[] { ("Corpo inteiro A", CorpoInteiroA), ("Corpo inteiro B", CorpoInteiroB) }),
            3 => ("ABC", "Empurrar, puxar e pernas: cada grupo uma vez por semana.",
                new[] { ("Empurrar: peito, ombros e tríceps", Empurrar), ("Puxar: costas e bíceps", Puxar), ("Pernas e abdômen", Pernas) }),
            4 => ("Superior e inferior (ABCD)", "Parte de cima e parte de baixo, duas vezes por semana cada.",
                new[] { ("Superior 1", Superior1), ("Inferior 1", Inferior1), ("Superior 2", Superior2), ("Inferior 2", Inferior2) }),
            5 => ("ABCDE", "Superior, inferior, empurrar, puxar e pernas.",
                new[] { ("Superior", Superior1), ("Inferior", Inferior1), ("Empurrar: peito, ombros e tríceps", Empurrar), ("Puxar: costas e bíceps", Puxar), ("Pernas e glúteos", Inferior2) }),
            _ => ("ABC duas vezes", "Empurrar, puxar e pernas, repetindo a sequência duas vezes na semana.",
                new[] { ("Empurrar: peito, ombros e tríceps", Empurrar), ("Puxar: costas e bíceps", Puxar), ("Pernas e abdômen", Pernas) }),
        };

        if (diasPorSemana == 7)
            descricao += " Descansar pelo menos um dia na semana ajuda a recuperar.";

        var fichasGeradas = fichas
            .Select((ficha, i) => new FichaGerada(
                ((char)('A' + i)).ToString(),
                ficha.nome,
                ficha.slugs.Select(slug => Prescrever(CatalogoExercicios.Obter(slug), objetivo)).ToList()))
            .ToList();

        return new TreinoGerado(nome, descricao, fichasGeradas);
    }

    /// <summary>Séries, repetições e descanso de um exercício para o objetivo.</summary>
    public static ItemGerado Prescrever(Exercicio exercicio, Objetivo objetivo)
    {
        if (exercicio.Medida == Medida.Segundos)
            return new ItemGerado(exercicio.Slug, 3, 30, 45, 45);

        var composto = exercicio.Tipo == TipoExercicio.Composto;
        var (series, repsMin, repsMax, descanso) = (objetivo, composto) switch
        {
            (Objetivo.GanharMassa, true) => (4, 6, 10, 120),
            (Objetivo.GanharMassa, false) => (3, 10, 12, 75),
            (Objetivo.Emagrecer, true) => (3, 8, 12, 90),
            (Objetivo.Emagrecer, false) => (3, 12, 15, 60),
            (Objetivo.Saude, true) => (3, 10, 12, 75),
            (Objetivo.Saude, false) => (2, 12, 15, 60),
            (_, true) => (3, 8, 12, 90),
            (_, false) => (3, 10, 12, 60),
        };

        return new ItemGerado(exercicio.Slug, series, repsMin, repsMax, descanso);
    }
}
