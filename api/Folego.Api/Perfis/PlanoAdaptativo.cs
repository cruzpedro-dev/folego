namespace Folego.Api.Perfis;

public record PesoNaData(DateOnly Data, double PesoKg);

public record AnaliseTendencia(
    bool DadosSuficientes,
    double? TendenciaKgPorSemana,
    double? PercentualPorSemana,
    int DeltaKcal,
    string Mensagem);

/// <summary>
/// Plano que se ajusta sozinho: olha a tendência real do peso nos check-ins (regressão linear das últimas
/// semanas) e sugere mexer na meta de calorias. Regras conservadoras, no máximo um ajuste por semana.
/// </summary>
public static class PlanoAdaptativo
{
    /// <summary>Janela de check-ins usada na tendência.</summary>
    public const int JanelaDias = 35;

    /// <summary>Os check-ins precisam cobrir pelo menos este intervalo.</summary>
    public const int IntervaloMinimoDias = 14;

    public const int AjusteMaximoKcal = 500;

    public const int DiasEntreAjustes = 7;

    public static AnaliseTendencia Analisar(Objetivo objetivo, IReadOnlyList<PesoNaData> pesos, DateOnly hoje)
    {
        var janela = pesos.Where(p => p.Data > hoje.AddDays(-JanelaDias) && p.Data <= hoje).OrderBy(p => p.Data).ToList();
        if (janela.Count < 2 || janela[^1].Data.DayNumber - janela[0].Data.DayNumber < IntervaloMinimoDias)
        {
            return new AnaliseTendencia(false, null, null, 0,
                "Para ajustar o plano, o Fôlego precisa de check-ins cobrindo pelo menos 2 semanas.");
        }

        var kgPorSemana = Inclinacao(janela) * 7;
        var pesoAtual = janela[^1].PesoKg;
        var pct = kgPorSemana / pesoAtual * 100;
        var tendencia = Math.Round(kgPorSemana, 2, MidpointRounding.AwayFromZero);
        var pctArredondado = Math.Round(pct, 2, MidpointRounding.AwayFromZero);
        var ritmo = $"{(kgPorSemana < 0 ? "perdendo" : "ganhando")} {Math.Abs(tendencia):0.0#} kg por semana ({Math.Abs(pctArredondado):0.0#}% do peso)";

        (int delta, string mensagem) = objetivo switch
        {
            Objetivo.Emagrecer when pct < -1.0 =>
                (+150, $"Você está {ritmo}, mais rápido que o recomendado (até 1% por semana). +150 kcal para preservar músculo e energia."),
            Objetivo.Emagrecer when pct > -0.25 =>
                (-100, $"Você está {ritmo}: o peso quase não mudou. −100 kcal para retomar a perda."),
            Objetivo.Emagrecer =>
                (0, $"Você está {ritmo}, dentro do ritmo saudável (0,25% a 1% por semana). Plano mantido."),

            Objetivo.GanharMassa when pct > 0.5 =>
                (-100, $"Você está {ritmo}, rápido demais (o ideal é até 0,5% por semana, para ganhar mais músculo que gordura). −100 kcal."),
            Objetivo.GanharMassa when pct < 0.1 =>
                (+100, $"Você está {ritmo}: o peso não está subindo. +100 kcal."),
            Objetivo.GanharMassa =>
                (0, $"Você está {ritmo}, dentro do ritmo bom para ganhar massa. Plano mantido."),

            _ when pct > 0.25 => (-100, $"Você está {ritmo}. Para manter o peso, −100 kcal."),
            _ when pct < -0.25 => (+100, $"Você está {ritmo}. Para manter o peso, +100 kcal."),
            _ => (0, "Seu peso está estável. Plano mantido."),
        };

        return new AnaliseTendencia(true, tendencia, pctArredondado, delta, mensagem);
    }

    /// <summary>Soma o ajuste ao total atual, respeitando o limite de ±500 kcal.</summary>
    public static int NovoAjuste(int ajusteAtual, int delta) =>
        Math.Clamp(ajusteAtual + delta, -AjusteMaximoKcal, AjusteMaximoKcal);

    /// <summary>Inclinação (kg por dia) da reta que melhor passa pelos pesos (mínimos quadrados).</summary>
    public static double Inclinacao(IReadOnlyList<PesoNaData> pesos)
    {
        var x0 = pesos[0].Data.DayNumber;
        var xs = pesos.Select(p => (double)(p.Data.DayNumber - x0)).ToArray();
        var ys = pesos.Select(p => p.PesoKg).ToArray();
        var mx = xs.Average();
        var my = ys.Average();
        var num = xs.Zip(ys).Sum(t => (t.First - mx) * (t.Second - my));
        var den = xs.Sum(x => (x - mx) * (x - mx));
        return den == 0 ? 0 : num / den;
    }
}
