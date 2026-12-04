using Folego.Api.Data;

namespace Folego.Api.Engajamento;

/// <summary>Conquista desbloqueada (a data fica guardada para mostrar "nova conquista").</summary>
public class ConquistaUsuario
{
    public int Id { get; set; }

    public required string UsuarioId { get; set; }

    public Usuario? Usuario { get; set; }

    public required string Codigo { get; set; }

    public DateTimeOffset ConquistadaEm { get; set; }
}

/// <summary>Números de tudo o que a pessoa já fez (base de pontos, sequências e conquistas).</summary>
public record Estatisticas(
    int Treinos,
    decimal VolumeTotalKg,
    int Recordes,
    int Checkins,
    int DiasMetaAgua,
    int DiasComDiario,
    int SequenciaAgua,
    int MaiorSequenciaAgua,
    int SequenciaDiario,
    int MaiorSequenciaDiario,
    int SemanasMetaTreino,
    int MaiorSequenciaSemanasTreino,
    int SequenciaCheckins,
    int Favoritas,
    bool TemDupla,
    bool BateuMetaPeso);

public record DefinicaoConquista(string Codigo, string Nome, string Descricao, Func<Estatisticas, (int Atual, int Alvo)> Progresso);

public record Nivel(int Numero, string Titulo, int PontosNivelAtual, int PontosProximoNivel);

/// <summary>Regras de pontos, níveis e conquistas (sem banco, testáveis à parte).</summary>
public static class Gamificacao
{
    public const int PontosTreino = 50;
    public const int PontosCheckin = 30;
    public const int PontosDiaAgua = 10;
    public const int PontosDiaDiario = 10;
    public const int PontosConquista = 100;

    public static readonly IReadOnlyList<DefinicaoConquista> Conquistas =
    [
        new("primeiro-treino", "Primeiro treino", "Terminou o primeiro treino.", e => (e.Treinos, 1)),
        new("treinos-10", "Pegando o ritmo", "10 treinos terminados.", e => (e.Treinos, 10)),
        new("treinos-50", "Frequentador", "50 treinos terminados.", e => (e.Treinos, 50)),
        new("treinos-100", "Cem treinos", "100 treinos terminados.", e => (e.Treinos, 100)),
        new("semana-completa", "Semana completa", "Bateu a meta de treinos de uma semana.", e => (Math.Min(e.SemanasMetaTreino, 1), 1)),
        new("semanas-4", "Um mês firme", "4 semanas seguidas batendo a meta de treinos.", e => (e.MaiorSequenciaSemanasTreino, 4)),
        new("primeiro-recorde", "Recorde pessoal", "Levantou mais carga do que nunca num exercício.", e => (e.Recordes, 1)),
        new("toneladas-10", "Dez toneladas", "10.000 kg levantados somando todos os treinos.", e => ((int)e.VolumeTotalKg, 10_000)),
        new("primeiro-checkin", "Primeira pesagem", "Fez o primeiro check-in semanal.", e => (e.Checkins, 1)),
        new("checkins-4", "Acompanhando de perto", "4 check-ins semanais seguidos.", e => (e.SequenciaCheckins, 4)),
        new("agua-7", "Hidratado", "7 dias seguidos na meta de água.", e => (e.MaiorSequenciaAgua, 7)),
        new("agua-30", "Fonte", "30 dias seguidos na meta de água.", e => (e.MaiorSequenciaAgua, 30)),
        new("diario-7", "Diário em dia", "7 dias seguidos registrando a alimentação.", e => (e.MaiorSequenciaDiario, 7)),
        new("diario-30", "Mês anotado", "30 dias seguidos registrando a alimentação.", e => (e.MaiorSequenciaDiario, 30)),
        new("favorita", "Refeição de sempre", "Salvou a primeira refeição favorita.", e => (e.Favoritas, 1)),
        new("meta-peso", "Meta alcançada", "Chegou ao peso meta do perfil.", e => (e.BateuMetaPeso ? 1 : 0, 1)),
        new("dupla", "Em dupla", "Formou uma dupla no modo casal.", e => (e.TemDupla ? 1 : 0, 1)),
    ];

    public static int Pontos(Estatisticas e, int conquistas) =>
        e.Treinos * PontosTreino + e.Checkins * PontosCheckin + e.DiasMetaAgua * PontosDiaAgua
        + e.DiasComDiario * PontosDiaDiario + conquistas * PontosConquista;

    /// <summary>O nível N começa em 100 × (N − 1)² pontos: 0, 100, 400, 900, 1.600…</summary>
    public static Nivel CalcularNivel(int pontos)
    {
        var n = (int)Math.Floor(Math.Sqrt(Math.Max(0, pontos) / 100.0)) + 1;
        var titulo = n switch
        {
            <= 2 => "Iniciante",
            <= 4 => "Constante",
            <= 7 => "Dedicado",
            <= 10 => "Atleta",
            _ => "Lenda",
        };
        return new Nivel(n, titulo, 100 * (n - 1) * (n - 1), 100 * n * n);
    }

    /// <summary>Maior sequência de dias seguidos (datas em qualquer ordem, sem repetição).</summary>
    public static int MaiorSequencia(IEnumerable<DateOnly> dias)
    {
        var ordenados = dias.Distinct().OrderBy(d => d).ToList();
        int maior = 0, atual = 0;
        for (var i = 0; i < ordenados.Count; i++)
        {
            atual = i > 0 && ordenados[i].DayNumber - ordenados[i - 1].DayNumber == 1 ? atual + 1 : 1;
            maior = Math.Max(maior, atual);
        }
        return maior;
    }

    /// <summary>
    /// Semanas seguidas batendo a meta de treinos. A semana atual só conta se já bateu (senão a sequência vem até a
    /// semana passada). Devolve (atual, maior).
    /// </summary>
    public static (int Atual, int Maior) SequenciaSemanas(IReadOnlyDictionary<DateOnly, int> treinosPorSemana, int meta, DateOnly semanaAtual)
    {
        if (meta <= 0)
            return (0, 0);
        var batidas = treinosPorSemana.Where(kv => kv.Value >= meta).Select(kv => kv.Key).ToHashSet();

        var maior = 0;
        foreach (var inicio in batidas)
        {
            if (batidas.Contains(inicio.AddDays(-7)))
                continue; // só começa a contar no início de cada sequência
            var tamanho = 0;
            for (var s = inicio; batidas.Contains(s); s = s.AddDays(7))
                tamanho++;
            maior = Math.Max(maior, tamanho);
        }

        var atual = 0;
        for (var s = batidas.Contains(semanaAtual) ? semanaAtual : semanaAtual.AddDays(-7); batidas.Contains(s); s = s.AddDays(-7))
            atual++;

        return (atual, maior);
    }

    /// <summary>Check-ins seguidos: cada um até 8 dias depois do anterior, e o último há no máximo 8 dias.</summary>
    public static int SequenciaCheckins(IReadOnlyList<DateOnly> datas, DateOnly hoje)
    {
        var ordenadas = datas.OrderByDescending(d => d).ToList();
        if (ordenadas.Count == 0 || hoje.DayNumber - ordenadas[0].DayNumber > 8)
            return 0;
        var seq = 1;
        for (var i = 1; i < ordenadas.Count && ordenadas[i - 1].DayNumber - ordenadas[i].DayNumber <= 8; i++)
            seq++;
        return seq;
    }
}
