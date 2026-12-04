namespace Folego.Api.Treinos;

public enum StatusMusculo
{
    /// <summary>Nenhuma série no período.</summary>
    Esquecido,

    /// <summary>Menos que o mínimo recomendado de séries na semana.</summary>
    Pouco,

    /// <summary>Dentro da faixa recomendada.</summary>
    Treinado,

    /// <summary>Acima do máximo recomendado (atenção à recuperação).</summary>
    Muito,
}

public record SerieMusculo(string ExercicioSlug, decimal CargaKg, int Repeticoes);

public record MusculoSemana(Musculo Musculo, string Nome, double Series, decimal VolumeKg, StatusMusculo Status);

/// <summary>
/// Quanto cada músculo trabalhou num período (base do corpo 3D): cada série conta 1 para o músculo principal do
/// exercício e 0,5 para cada secundário. Faixa semanal recomendada: 10 a 20 séries para os grupos grandes; para os
/// pequenos e para quem treina pouco, 4 séries já contam como treinado.
/// </summary>
public static class AnaliseMusculos
{
    public const double SeriesMinimas = 4;
    public const double SeriesMaximas = 20;

    public static IReadOnlyList<MusculoSemana> Calcular(IEnumerable<SerieMusculo> series)
    {
        var contagem = Enum.GetValues<Musculo>().ToDictionary(m => m, _ => (Series: 0.0, Volume: 0m));

        foreach (var s in series)
        {
            if (CatalogoExercicios.Buscar(s.ExercicioSlug) is not { } e)
                continue;
            var volume = e.UsaCarga ? s.CargaKg * s.Repeticoes : 0;
            var (series1, volume1) = contagem[e.MusculoPrincipal];
            contagem[e.MusculoPrincipal] = (series1 + 1, volume1 + volume);
            foreach (var secundario in e.MusculosSecundarios)
            {
                var (sS, vS) = contagem[secundario];
                contagem[secundario] = (sS + 0.5, vS + volume / 2);
            }
        }

        return contagem
            .Select(kv => new MusculoSemana(kv.Key, CatalogoExercicios.NomeMusculo(kv.Key), kv.Value.Series,
                kv.Value.Volume, Status(kv.Value.Series)))
            .ToList();
    }

    public static StatusMusculo Status(double series) => series switch
    {
        0 => StatusMusculo.Esquecido,
        < SeriesMinimas => StatusMusculo.Pouco,
        > SeriesMaximas => StatusMusculo.Muito,
        _ => StatusMusculo.Treinado,
    };
}
