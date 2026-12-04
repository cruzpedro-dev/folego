using System.Globalization;

namespace Folego.Api.Notificacoes;

/// <summary>O que o motor sabe da pessoa na hora de decidir os lembretes (tudo no horário de Brasília).</summary>
public record SituacaoLembretes(
    DateTime Agora,
    PreferenciasLembretes Preferencias,
    int AguaHojeMl,
    int MetaAguaMl,
    int? TreinosPorSemana,
    int TreinosNaSemana,
    bool TreinouHoje,
    bool TreinouOntem,
    bool TemPerfil,
    DateOnly? UltimoCheckin);

/// <summary>Uma notificação pronta. <see cref="Url"/> é a rota do PWA aberta ao tocar.</summary>
public record Lembrete(TipoLembrete Tipo, int Janela, string Titulo, string Corpo, string Url);

/// <summary>
/// Regras dos lembretes: só avisa quando faz diferença (atrás na água, treino necessário para a meta, check-in
/// pendente). O disparo roda de tempos em tempos; o <see cref="LembreteEnviado"/> evita repetir.
/// </summary>
public static class RegrasLembretes
{
    /// <summary>Depois do horário escolhido, até quando o lembrete ainda vale (se o disparo atrasar).</summary>
    public static readonly TimeSpan JanelaEnvio = TimeSpan.FromHours(3);

    /// <summary>Folga na água: estar até um copo atrás do ritmo não gera aviso.</summary>
    public const int ToleranciaAguaMl = 250;

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static IReadOnlyList<Lembrete> Avaliar(SituacaoLembretes s)
    {
        var lembretes = new List<Lembrete>();
        if (Agua(s) is { } agua) lembretes.Add(agua);
        if (Treino(s) is { } treino) lembretes.Add(treino);
        if (Checkin(s) is { } checkin) lembretes.Add(checkin);
        return lembretes;
    }

    /// <summary>
    /// Água: a cada N horas entre o início e o fim, compara o que foi bebido com o ritmo esperado
    /// (meta proporcional ao tempo passado). Só avisa quem está atrás.
    /// </summary>
    public static Lembrete? Agua(SituacaoLembretes s)
    {
        var p = s.Preferencias;
        if (!p.Agua || s.MetaAguaMl <= 0 || s.AguaHojeMl >= s.MetaAguaMl || p.AguaFim <= p.AguaInicio) return null;

        var agora = TimeOnly.FromDateTime(s.Agora);
        if (agora < p.AguaInicio || agora > p.AguaFim) return null;

        var passado = agora - p.AguaInicio;
        var janela = (int)(passado.TotalHours / Math.Clamp(p.AguaIntervaloHoras, 1, 4));
        if (janela < 1) return null; // a primeira conferência é um intervalo depois do início

        var fracao = passado.TotalMinutes / (p.AguaFim - p.AguaInicio).TotalMinutes;
        var esperado = (int)(s.MetaAguaMl * Math.Min(1, fracao));
        if (s.AguaHojeMl + ToleranciaAguaMl >= esperado) return null;

        return new Lembrete(TipoLembrete.Agua, janela, "Hora de beber água",
            $"Você bebeu {Volume(s.AguaHojeMl)} de {Volume(s.MetaAguaMl)} hoje. Que tal um copo agora?", "/");
    }

    /// <summary>
    /// Treino: no horário escolhido, se ainda falta treino na semana e hoje não teve. Depois de um dia de treino,
    /// só lembra se hoje for necessário para fechar a meta (o descanso também faz parte).
    /// </summary>
    public static Lembrete? Treino(SituacaoLembretes s)
    {
        var p = s.Preferencias;
        if (!p.Treino || s.TreinosPorSemana is not > 0 || s.TreinouHoje || !DentroDaJanela(s.Agora, p.TreinoHorario)) return null;

        var faltam = s.TreinosPorSemana.Value - s.TreinosNaSemana;
        if (faltam <= 0) return null;

        var diasRestantes = 7 - ((int)s.Agora.DayOfWeek + 6) % 7; // contando hoje, até domingo
        var hojeNecessario = faltam >= diasRestantes;
        if (s.TreinouOntem && !hojeNecessario) return null;

        var falta = $"{(faltam == 1 ? "Falta" : "Faltam")} {Plural(faltam, "treino", "treinos")}";
        var corpo = faltam > diasRestantes
            ? "A meta da semana não fecha mais, mas cada treino conta. Bora hoje?"
            : hojeNecessario
                ? $"{falta} e {(diasRestantes == 1 ? "resta" : "restam")} {Plural(diasRestantes, "dia", "dias")} na semana: hoje é dia de treinar."
                : $"{falta} para a meta da semana. Que tal hoje?";

        return new Lembrete(TipoLembrete.Treino, 0, "Hora do treino", corpo, "/treino");
    }

    /// <summary>Check-in: no dia e horário escolhidos, se o check-in da semana está pendente (último há 7+ dias).</summary>
    public static Lembrete? Checkin(SituacaoLembretes s)
    {
        var p = s.Preferencias;
        if (!p.Checkin || !s.TemPerfil || s.Agora.DayOfWeek != p.CheckinDia || !DentroDaJanela(s.Agora, p.CheckinHorario)) return null;

        var hoje = DateOnly.FromDateTime(s.Agora);
        if (s.UltimoCheckin is { } ultimo && ultimo.AddDays(7) > hoje) return null;

        var corpo = s.UltimoCheckin is null
            ? "Registre o primeiro check-in: é com o peso de cada semana que o plano se ajusta a você."
            : "Hora do check-in semanal: o peso da semana ajusta a sua meta de calorias.";
        return new Lembrete(TipoLembrete.Checkin, 0, "Check-in da semana", corpo, "/checkin");
    }

    private static bool DentroDaJanela(DateTime agora, TimeOnly horario)
    {
        var desde = agora.TimeOfDay - horario.ToTimeSpan();
        return desde >= TimeSpan.Zero && desde < JanelaEnvio;
    }

    private static string Volume(int ml) =>
        ml < 1000 ? $"{ml} ml" : (ml / 1000.0).ToString("0.#", PtBr) + " L";

    private static string Plural(int n, string um, string varios) => $"{n} {(n == 1 ? um : varios)}";
}
