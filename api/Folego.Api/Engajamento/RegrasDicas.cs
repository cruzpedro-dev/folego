using System.Globalization;
using Folego.Api.Perfis;

namespace Folego.Api.Engajamento;

public enum CategoriaDica
{
    Perfil,
    Agua,
    Sono,
    Alimentacao,
    Treino,
    Movimento,
    CheckIn,
    Parabens,
    Geral,
}

public record Dica(string Codigo, CategoriaDica Categoria, string Titulo, string Texto, int Prioridade);

/// <summary>
/// Dicas do dia por regras (sem IA): olham ontem, hoje e a semana e escolhem as mais úteis.
/// Tom: incentivo, nunca culpa; nada de diagnóstico ou receita de remédio.
/// </summary>
public static class RegrasDicas
{
    public const int Quantidade = 3;

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private static string L(int ml) => (ml / 1000.0).ToString("0.##", PtBr);

    /// <summary>Dicas gerais (quando os dados não pedem nada específico), giram com o dia.</summary>
    private static readonly (string Titulo, string Texto)[] Gerais =
    [
        ("Prato colorido", "Metade do prato com legumes e verduras ajuda a bater fibras e vitaminas sem pesar nas calorias."),
        ("Proteína espalhada", "Dividir a proteína entre as refeições (e não só no jantar) ajuda a recuperar os músculos."),
        ("Água à vista", "Uma garrafa sempre por perto é o jeito mais simples de lembrar de beber água."),
        ("Descanso também é treino", "Os músculos crescem na recuperação. Dormir bem conta tanto quanto treinar."),
        ("Planeje o amanhã", "Deixar a marmita ou o lanche pronto na véspera evita decisões com fome."),
        ("Ande mais", "Descer um ponto antes ou usar a escada soma passos sem precisar de tempo extra."),
        ("Mastigue com calma", "Comer devagar dá tempo do corpo perceber a saciedade."),
        ("Progresso, não perfeição", "Um dia fora do plano não apaga a semana. O que conta é a média."),
        ("Aquecimento", "Cinco minutos de aquecimento e séries leves antes da carga pesada protegem as articulações."),
        ("Lanche esperto", "Fruta com uma fonte de proteína (iogurte, castanhas) segura a fome até a próxima refeição."),
    ];

    public static IReadOnlyList<Dica> Gerar(Metricas m, DateOnly hoje)
    {
        var dicas = new List<Dica>();
        var ontem = m.Dias.FirstOrDefault(d => d.Data == hoje.AddDays(-1));
        var registrouOntem = ontem is not null && ontem.ItensDiario >= 2;

        if (!m.TemPerfil)
            dicas.Add(new("perfil", CategoriaDica.Perfil, "Complete seu perfil",
                "Com peso, altura e objetivo, o Fôlego calcula suas metas de calorias, proteína e água.", 100));

        if (m.CheckinPendente)
            dicas.Add(new("checkin", CategoriaDica.CheckIn, "Hora do check-in",
                "Registre seu peso desta semana para o plano se ajustar ao seu ritmo real.", 85));

        // Água
        if (ontem is not null && ontem.AguaMl > 0 && ontem.AguaMl < m.Metas.AguaMl * 0.7)
            dicas.Add(new("agua-ontem", CategoriaDica.Agua, "Mais água hoje",
                $"Ontem foram {L(ontem.AguaMl)} de {L(m.Metas.AguaMl)} litros. Que tal um copo agora e outro em cada refeição?", 80));
        else if (m.SequenciaAgua >= 3)
            dicas.Add(new("agua-sequencia", CategoriaDica.Parabens, $"{m.SequenciaAgua} dias seguidos na meta de água",
                "Hidratação em dia ajuda no treino, no intestino e na disposição. Continue assim!", 45));

        // Sono
        if (ontem?.SonoHoras is { } sono && sono < 6)
            dicas.Add(new("sono-pouco", CategoriaDica.Sono, "Noite curta",
                $"Você dormiu {sono.ToString("0.#", PtBr)} h. Se der, deite mais cedo hoje e evite telas na última hora antes de dormir.", 75));
        else if (ontem?.SonoHoras is >= 7)
            dicas.Add(new("sono-bom", CategoriaDica.Parabens, "Sono em dia",
                "Dormir 7 horas ou mais ajuda a controlar a fome e a recuperar do treino.", 30));

        // Alimentação (só com o diário de ontem preenchido)
        if (registrouOntem && m.Metas.ProteinaG is { } metaProt && ontem!.ProteinaG < metaProt * 0.7)
        {
            var exemplos = m.Restricoes.Vegano
                ? "tofu, lentilha, grão-de-bico ou feijão"
                : m.Restricoes.Vegetariano
                    ? "ovos, iogurte, tofu ou lentilha"
                    : "ovos, frango, peixe, iogurte ou feijão";
            dicas.Add(new("proteina-baixa", CategoriaDica.Alimentacao, "Um reforço de proteína",
                $"Ontem foram {ontem.ProteinaG:0} g de {metaProt} g de proteína. Inclua {exemplos} em mais uma refeição.", 70));
        }

        if (registrouOntem && m.Metas.Kcal is { } metaKcal)
        {
            if (m.Objetivo == Objetivo.Emagrecer && ontem!.Kcal > metaKcal * 1.15)
                dicas.Add(new("kcal-acima", CategoriaDica.Alimentacao, "Ontem passou um pouco",
                    $"Foram {ontem.Kcal:0} kcal para uma meta de {metaKcal}. Sem culpa: hoje é um dia novo, e o que conta é a média da semana.", 60));
            else if (ontem!.Kcal < metaKcal * 0.6)
                dicas.Add(new("kcal-baixa", CategoriaDica.Alimentacao, "Comer pouco também atrapalha",
                    $"Ontem foram {ontem.Kcal:0} kcal registradas para uma meta de {metaKcal}. Se não foi esquecimento no diário, capriche nas refeições de hoje.", 65));
        }

        if (registrouOntem && ontem!.FibraG < 15)
            dicas.Add(new("fibra-baixa", CategoriaDica.Alimentacao, "Fibras",
                "Frutas com casca, legumes, aveia e feijão ajudam o intestino e a saciedade.", 40));

        // Treino
        if (m.TemPlanoTreino && m.Metas.DiasTreinoSemana > 0)
        {
            var inicioSemana = hoje.AddDays(-(((int)hoje.DayOfWeek + 6) % 7));
            var feitos = m.Dias.Where(d => d.Data >= inicioSemana && d.Data <= hoje).Sum(d => d.Treinos);
            var diasRestantes = 7 - (hoje.DayNumber - inicioSemana.DayNumber);
            var faltam = m.Metas.DiasTreinoSemana - feitos;

            if (feitos >= m.Metas.DiasTreinoSemana)
                dicas.Add(new("treino-meta", CategoriaDica.Parabens, "Meta de treinos da semana cumprida",
                    "Aproveite os outros dias para descansar ou fazer uma caminhada leve.", 50));
            else if (faltam > 0 && faltam >= diasRestantes)
                dicas.Add(new("treino-atrasado", CategoriaDica.Treino, $"Faltam {faltam} treino{(faltam > 1 ? "s" : "")} esta semana",
                    "Um treino mais curto vale mais que nenhum. Que tal o próximo da sua divisão hoje?", 55));

            if (m.UltimoTreino is { } ultimo && hoje.DayNumber - ultimo.DayNumber >= 4)
                dicas.Add(new("treino-parado", CategoriaDica.Treino, "Bora voltar?",
                    $"Seu último treino foi há {hoje.DayNumber - ultimo.DayNumber} dias. Comece leve: o importante é retomar o ritmo.", 60));
        }
        else if (m.TemPerfil && !m.TemPlanoTreino)
        {
            dicas.Add(new("treino-montar", CategoriaDica.Treino, "Monte seu treino",
                "Na aba Treino o Fôlego monta uma divisão pelos dias que você vai à academia.", 50));
        }

        // Movimento
        if (ontem?.Passos is { } passos && passos < 5000)
            dicas.Add(new("passos-poucos", CategoriaDica.Movimento, "Mais passos",
                $"Ontem foram {passos.ToString("N0", PtBr)} passos. Uma caminhada de 15 minutos soma uns 1.500.", 35));

        // Dicas gerais do dia (reservas, giram com o dia), para sempre ter 3.
        for (var i = 0; i < Quantidade; i++)
        {
            var indice = (hoje.DayNumber + i) % Gerais.Length;
            dicas.Add(new($"geral-{indice}", CategoriaDica.Geral, Gerais[indice].Titulo, Gerais[indice].Texto, 10 - i));
        }

        // As mais importantes, uma por categoria (as gerais podem repetir a categoria).
        return dicas
            .OrderByDescending(d => d.Prioridade)
            .DistinctBy(d => d.Categoria == CategoriaDica.Geral ? d.Codigo : d.Categoria.ToString())
            .Take(Quantidade)
            .ToList();
    }
}
