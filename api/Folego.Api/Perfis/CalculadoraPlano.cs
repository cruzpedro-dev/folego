namespace Folego.Api.Perfis;

public record DadosCalculo(
    int Idade,
    Sexo Sexo,
    int AlturaCm,
    double PesoKg,
    NivelAtividade NivelAtividade,
    Objetivo Objetivo,
    bool GestanteOuAmamentando = false,
    bool CondicaoSaudeDieta = false,
    bool HistoricoTranstornoAlimentar = false,
    int AjusteKcal = 0);

public record Macros(int ProteinaG, int CarboidratoG, int GorduraG);

public record PlanoCalculado(
    int TmbKcal,
    int GastoDiarioKcal,
    int MetaKcal,
    Macros Macros,
    int AguaMl,
    IReadOnlyList<string> Avisos);

/// <summary>
/// Resultado do cálculo. Quando <see cref="Bloqueio"/> vem preenchido, o app não monta o plano
/// e mostra a orientação de procurar um profissional.
/// </summary>
public record ResultadoPlano(double Imc, string CategoriaImc, PlanoCalculado? Plano, string? Bloqueio);

/// <summary>
/// Gasto calórico, meta de calorias, macros e água. Cálculo normal, sem IA, com as regras de segurança
/// da seção 4 do planejamento. São estimativas para adultos saudáveis, não prescrição.
/// </summary>
public static class CalculadoraPlano
{
    public const int IdadeMinima = 18;

    // Ninguém recebe meta abaixo disso (nem abaixo do próprio gasto em repouso).
    public const int MinimoKcalMasculino = 1500;
    public const int MinimoKcalFeminino = 1200;

    // Déficit para emagrecer: 20% do gasto, no máximo 500 kcal/dia (~0,5 kg por semana).
    private const double DeficitPercentual = 0.20;
    private const double DeficitMaximoKcal = 500;

    // Superávit para ganhar massa: 10% do gasto, no máximo 300 kcal/dia.
    private const double SuperavitPercentual = 0.10;
    private const double SuperavitMaximoKcal = 300;

    private const double GorduraPercentualKcal = 0.25;
    private const double GorduraMinimaGPorKg = 0.6;
    private const double AguaMlPorKg = 35;

    public static ResultadoPlano Calcular(DadosCalculo d)
    {
        var alturaM = d.AlturaCm / 100.0;
        var imc = Math.Round(d.PesoKg / (alturaM * alturaM), 1, MidpointRounding.AwayFromZero);
        var categoria = CategoriaImc(imc);

        if (MotivoBloqueio(d, imc) is { } motivo)
            return new ResultadoPlano(imc, categoria, null, motivo);

        var avisos = new List<string>();

        // Mifflin-St Jeor (1990).
        var tmb = 10 * d.PesoKg + 6.25 * d.AlturaCm - 5 * d.Idade + (d.Sexo == Sexo.Masculino ? 5 : -161);
        var gasto = tmb * FatorAtividade(d.NivelAtividade);

        var meta = d.Objetivo switch
        {
            Objetivo.Emagrecer => gasto - Math.Min(gasto * DeficitPercentual, DeficitMaximoKcal),
            Objetivo.GanharMassa => gasto + Math.Min(gasto * SuperavitPercentual, SuperavitMaximoKcal),
            _ => gasto,
        };

        // Ajuste do plano adaptativo (check-ins semanais). O mínimo seguro abaixo continua valendo.
        if (d.AjusteKcal != 0)
        {
            meta += d.AjusteKcal;
            avisos.Add($"Meta ajustada em {d.AjusteKcal:+#;−#} kcal pelo acompanhamento do seu peso.");
        }

        var minimo = Math.Max(tmb, d.Sexo == Sexo.Masculino ? MinimoKcalMasculino : MinimoKcalFeminino);
        if (meta < minimo)
        {
            meta = minimo;
            avisos.Add("A meta foi ajustada para não ficar abaixo do mínimo seguro de calorias.");
        }

        var metaKcal = ArredondarDez(meta);

        // Com obesidade, proteína e água pelo peso que daria IMC 25, para não exagerar.
        var pesoReferencia = imc >= 30 ? 25 * alturaM * alturaM : d.PesoKg;

        var proteinaG = (int)Math.Round(pesoReferencia * ProteinaGPorKg(d.Objetivo), MidpointRounding.AwayFromZero);
        var gorduraG = (int)Math.Round(
            Math.Max(metaKcal * GorduraPercentualKcal / 9, pesoReferencia * GorduraMinimaGPorKg),
            MidpointRounding.AwayFromZero);
        var carboidratoG = Math.Max(0, (int)Math.Round((metaKcal - proteinaG * 4 - gorduraG * 9) / 4.0, MidpointRounding.AwayFromZero));

        var aguaMl = (int)(Math.Round(pesoReferencia * AguaMlPorKg / 50, MidpointRounding.AwayFromZero) * 50);

        if (d.Idade >= 65)
            avisos.Add("Acima dos 65 anos, vale confirmar as metas com um médico ou nutricionista.");

        var plano = new PlanoCalculado(
            ArredondarDez(tmb),
            ArredondarDez(gasto),
            metaKcal,
            new Macros(proteinaG, carboidratoG, gorduraG),
            aguaMl,
            avisos);

        return new ResultadoPlano(imc, categoria, plano, null);
    }

    public static int CalcularIdade(DateOnly nascimento, DateOnly hoje)
    {
        // Compara mês e dia: quem nasceu em 29/02 faz aniversário em 01/03 nos anos não bissextos.
        var idade = hoje.Year - nascimento.Year;
        if ((hoje.Month, hoje.Day).CompareTo((nascimento.Month, nascimento.Day)) < 0)
            idade--;
        return idade;
    }

    public static double FatorAtividade(NivelAtividade nivel) => nivel switch
    {
        NivelAtividade.Sedentario => 1.2,
        NivelAtividade.Leve => 1.375,
        NivelAtividade.Moderado => 1.55,
        NivelAtividade.Intenso => 1.725,
        NivelAtividade.MuitoIntenso => 1.9,
        _ => throw new ArgumentOutOfRangeException(nameof(nivel)),
    };

    public static double ProteinaGPorKg(Objetivo objetivo) => objetivo switch
    {
        Objetivo.Emagrecer => 2.0,
        Objetivo.GanharMassa => 1.8,
        Objetivo.Manter => 1.6,
        Objetivo.Saude => 1.2,
        _ => throw new ArgumentOutOfRangeException(nameof(objetivo)),
    };

    public static string CategoriaImc(double imc) => imc switch
    {
        < 18.5 => "Abaixo do peso",
        < 25 => "Peso adequado",
        < 30 => "Sobrepeso",
        < 35 => "Obesidade grau I",
        < 40 => "Obesidade grau II",
        _ => "Obesidade grau III",
    };

    private static string? MotivoBloqueio(DadosCalculo d, double imc)
    {
        if (d.Idade < IdadeMinima)
            return "O Fôlego monta planos só para adultos. Para menores de 18 anos, procure um nutricionista ou médico.";
        if (d.GestanteOuAmamentando)
            return "Na gravidez e na amamentação a necessidade de energia muda. Monte o plano com seu médico ou nutricionista.";
        if (d.CondicaoSaudeDieta)
            return "Como você tem uma condição de saúde que pede alimentação orientada, monte o plano com seu médico ou nutricionista.";
        if (d.HistoricoTranstornoAlimentar)
            return "Por segurança, o Fôlego não monta metas de calorias para quem tem ou teve transtorno alimentar. Converse com um profissional de saúde.";
        if (d.Objetivo == Objetivo.Emagrecer && imc < 18.5)
            return "Seu IMC já está abaixo da faixa saudável, então o Fôlego não monta plano para emagrecer. Converse com um médico ou nutricionista.";
        return null;
    }

    private static int ArredondarDez(double kcal) =>
        (int)(Math.Round(kcal / 10, MidpointRounding.AwayFromZero) * 10);
}
