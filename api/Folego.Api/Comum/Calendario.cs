namespace Folego.Api.Comum;

/// <summary>Datas do app no horário de Brasília (o servidor roda em UTC).</summary>
public static class Calendario
{
    public static readonly TimeZoneInfo FusoBrasil = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    /// <summary>Quantos dias para trás dá para registrar (esqueceu de marcar ontem, por exemplo).</summary>
    public const int DiasEditaveis = 60;

    public static DateOnly Hoje(TimeProvider relogio) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(relogio.GetUtcNow(), FusoBrasil).DateTime);

    /// <summary>Segunda-feira 00:00 da semana atual, no horário de Brasília.</summary>
    public static DateTimeOffset InicioDaSemana(TimeProvider relogio)
    {
        var agora = TimeZoneInfo.ConvertTime(relogio.GetUtcNow(), FusoBrasil);
        var diasDesdeSegunda = ((int)agora.DayOfWeek + 6) % 7;
        var segunda = agora.Date.AddDays(-diasDesdeSegunda);
        return new DateTimeOffset(segunda, FusoBrasil.GetUtcOffset(segunda));
    }

    /// <summary>A data pode ser registrada? (de hoje até <see cref="DiasEditaveis"/> dias atrás)</summary>
    public static bool Editavel(DateOnly data, DateOnly hoje) => data <= hoje && data >= hoje.AddDays(-DiasEditaveis);
}
