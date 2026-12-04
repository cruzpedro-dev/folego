namespace Folego.Api.Habitos;

/// <summary>Metas padrão e a sequência de dias (sem banco, para testar à parte).</summary>
public static class RegrasHabitos
{
    /// <summary>Sem perfil, a meta de água é 2 litros.</summary>
    public const int AguaPadraoMl = 2000;

    /// <summary>Adultos: 7 a 9 horas por noite.</summary>
    public const decimal SonoMetaHoras = 7;

    public const int PassosMeta = 8000;

    public const int AguaMaximaPorDiaMl = 10_000;

    /// <summary>
    /// Dias seguidos batendo a meta, contando até hoje. Se hoje ainda não bateu, conta até ontem
    /// (o dia ainda não acabou, então a sequência não quebrou).
    /// </summary>
    public static int Sequencia(IEnumerable<DateOnly> diasQueBateram, DateOnly hoje)
    {
        var dias = diasQueBateram.ToHashSet();
        var dia = dias.Contains(hoje) ? hoje : hoje.AddDays(-1);
        var sequencia = 0;
        while (dias.Contains(dia))
        {
            sequencia++;
            dia = dia.AddDays(-1);
        }
        return sequencia;
    }
}
