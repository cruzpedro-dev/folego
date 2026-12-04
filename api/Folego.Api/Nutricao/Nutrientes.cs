namespace Folego.Api.Nutricao;

/// <summary>Soma de nutrientes de uma porção (ou de vários itens). Valores ausentes na TACO contam como 0.</summary>
public record Nutrientes(double Kcal, double ProteinaG, double CarboidratoG, double GorduraG, double FibraG, double SodioMg)
{
    public static readonly Nutrientes Zero = new(0, 0, 0, 0, 0, 0);

    public static Nutrientes De(Alimento a, decimal gramas)
    {
        var f = (double)gramas / 100;
        return new Nutrientes(
            (a.Kcal ?? 0) * f,
            (a.ProteinaG ?? 0) * f,
            (a.CarboidratoG ?? 0) * f,
            (a.GorduraG ?? 0) * f,
            (a.FibraG ?? 0) * f,
            (a.SodioMg ?? 0) * f);
    }

    public static Nutrientes operator +(Nutrientes x, Nutrientes y) => new(
        x.Kcal + y.Kcal,
        x.ProteinaG + y.ProteinaG,
        x.CarboidratoG + y.CarboidratoG,
        x.GorduraG + y.GorduraG,
        x.FibraG + y.FibraG,
        x.SodioMg + y.SodioMg);

    public static Nutrientes Somar(IEnumerable<Nutrientes> itens) => itens.Aggregate(Zero, (soma, n) => soma + n);

    /// <summary>Arredondado para mostrar: kcal e mg inteiros, gramas com 1 casa.</summary>
    public Nutrientes Arredondado() => new(
        Math.Round(Kcal, MidpointRounding.AwayFromZero),
        Math.Round(ProteinaG, 1, MidpointRounding.AwayFromZero),
        Math.Round(CarboidratoG, 1, MidpointRounding.AwayFromZero),
        Math.Round(GorduraG, 1, MidpointRounding.AwayFromZero),
        Math.Round(FibraG, 1, MidpointRounding.AwayFromZero),
        Math.Round(SodioMg, MidpointRounding.AwayFromZero));
}
