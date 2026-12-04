namespace Folego.Api.Treinos;

public record SerieFeita(decimal CargaKg, int Repeticoes);

public enum TipoSugestao
{
    PrimeiraVez,
    Subir,
    Manter,
    Baixar,
}

public record SugestaoCarga(TipoSugestao Tipo, decimal? CargaKg, string Mensagem);

/// <summary>
/// Progressão dupla: fica na mesma carga subindo as repetições; quando todas as séries chegam
/// no máximo da faixa, sobe a carga. Se nenhuma série chegou no mínimo, baixa um pouco.
/// </summary>
public static class ProgressaoCarga
{
    public static SugestaoCarga Sugerir(Exercicio exercicio, int series, int repsMin, int repsMax, IReadOnlyList<SerieFeita> ultimaVez)
    {
        var unidade = exercicio.Medida == Medida.Segundos ? "s" : " repetições";

        if (ultimaVez.Count == 0)
        {
            return exercicio.UsaCarga
                ? new(TipoSugestao.PrimeiraVez, null,
                    "Primeira vez: comece leve e ache uma carga em que as últimas repetições fiquem difíceis, sem perder a postura.")
                : new(TipoSugestao.PrimeiraVez, null,
                    $"Primeira vez: faça o que conseguir com boa postura, até {repsMax}{unidade}.");
        }

        if (!exercicio.UsaCarga)
        {
            var completas = ultimaVez.Count(s => s.Repeticoes >= repsMax);
            var passo = exercicio.Medida == Medida.Segundos ? "5 s a mais" : "uma repetição a mais";
            return completas >= series
                ? new(TipoSugestao.Subir, null, $"Você chegou a {repsMax}{unidade} em todas as séries: tente {passo} ou uma variação mais difícil.")
                : new(TipoSugestao.Manter, null, $"Tente {passo} que da última vez em cada série.");
        }

        // Carga de trabalho: a maior carga com que fez pelo menos o mínimo de repetições.
        var validas = ultimaVez.Where(s => s.Repeticoes >= repsMin).ToList();
        if (validas.Count == 0)
        {
            var maior = ultimaVez.Max(s => s.CargaKg);
            var menor = Math.Max(0, Arredondar(maior - Incremento(exercicio)));
            return new(TipoSugestao.Baixar, menor,
                $"Da última vez nenhuma série chegou a {repsMin} repetições com {Formatar(maior)} kg: baixe para {Formatar(menor)} kg.");
        }

        var carga = validas.Max(s => s.CargaKg);
        var noMaximo = ultimaVez.Count(s => s.CargaKg >= carga && s.Repeticoes >= repsMax);

        if (noMaximo >= series)
        {
            var nova = Arredondar(carga + Incremento(exercicio));
            return new(TipoSugestao.Subir, nova,
                $"Você fez {repsMax} repetições em todas as séries com {Formatar(carga)} kg: suba para {Formatar(nova)} kg.");
        }

        return new(TipoSugestao.Manter, carga,
            $"Mantenha {Formatar(carga)} kg e tente uma repetição a mais em cada série (meta: {repsMax}).");
    }

    /// <summary>Quanto subir de cada vez, conforme o equipamento e o tamanho do músculo.</summary>
    public static decimal Incremento(Exercicio exercicio) => exercicio switch
    {
        { Equipamento: Equipamento.Halteres } => 2m,
        { Equipamento: Equipamento.Kettlebell } => 4m,
        { Tipo: TipoExercicio.Composto, MusculoPrincipal: Musculo.Quadriceps or Musculo.Posteriores or Musculo.Gluteos } => 5m,
        _ => 2.5m,
    };

    private static decimal Arredondar(decimal kg) => Math.Round(kg * 2, MidpointRounding.AwayFromZero) / 2;

    private static string Formatar(decimal kg) => kg.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
}
