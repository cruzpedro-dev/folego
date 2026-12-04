using System.Globalization;
using Folego.Api.Perfis;

namespace Folego.Api.Engajamento;

public record ResumoTreinos(int Feitos, int Meta, decimal VolumeKg);

public record ResumoAgua(int DiasNaMeta, int MediaMl, int MetaMl);

public record ResumoSono(decimal? MediaHoras, int DiasInformados);

public record ResumoAlimentacao(int DiasRegistrados, int? MediaKcal, int? MetaKcal, int? MediaProteinaG, int? MetaProteinaG);

public record ResumoPeso(decimal? Inicio, decimal? Fim, decimal? Variacao);

public record Resumo(
    DateOnly Inicio,
    DateOnly Fim,
    bool EmAndamento,
    ResumoTreinos Treinos,
    ResumoAgua Agua,
    ResumoSono Sono,
    int? MediaPassos,
    ResumoAlimentacao Alimentacao,
    ResumoPeso Peso,
    IReadOnlyList<string> Destaques,
    IReadOnlyList<string> Atencao,
    string Mensagem);

/// <summary>Resumo da semana (segunda a domingo) com destaques, pontos de atenção e mensagem, por regras.</summary>
public static class ResumoSemanal
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static DateOnly InicioDaSemana(DateOnly dia) => dia.AddDays(-(((int)dia.DayOfWeek + 6) % 7));

    public static Resumo Montar(Metricas m, DateOnly hoje, string nome)
    {
        var dias = m.Dias.Where(d => d.Data <= hoje).ToList();
        var emAndamento = m.Ate >= hoje;

        var treinos = new ResumoTreinos(dias.Sum(d => d.Treinos), m.Metas.DiasTreinoSemana, dias.Sum(d => d.VolumeKg));

        var comAgua = dias.Where(d => d.AguaMl > 0).ToList();
        var agua = new ResumoAgua(dias.Count(d => d.AguaMl >= m.Metas.AguaMl),
            comAgua.Count == 0 ? 0 : (int)comAgua.Average(d => d.AguaMl), m.Metas.AguaMl);

        var sonos = dias.Where(d => d.SonoHoras is not null).Select(d => d.SonoHoras!.Value).ToList();
        var sono = new ResumoSono(sonos.Count == 0 ? null : Math.Round(sonos.Average(), 1, MidpointRounding.AwayFromZero), sonos.Count);

        var passos = dias.Where(d => d.Passos is not null).Select(d => d.Passos!.Value).ToList();

        var comDiario = dias.Where(d => d.ItensDiario >= 2).ToList();
        var alimentacao = new ResumoAlimentacao(
            comDiario.Count,
            comDiario.Count == 0 ? null : (int)Math.Round(comDiario.Average(d => d.Kcal)),
            m.Metas.Kcal,
            comDiario.Count == 0 ? null : (int)Math.Round(comDiario.Average(d => d.ProteinaG)),
            m.Metas.ProteinaG);

        var peso = m.Checkins.Count == 0
            ? new ResumoPeso(null, null, null)
            : new ResumoPeso(m.Checkins[0].PesoKg, m.Checkins[^1].PesoKg,
                m.Checkins.Count > 1 ? m.Checkins[^1].PesoKg - m.Checkins[0].PesoKg : null);

        var destaques = new List<string>();
        var atencao = new List<string>();

        if (treinos.Meta > 0 && treinos.Feitos >= treinos.Meta)
            destaques.Add($"Bateu a meta de treinos: {treinos.Feitos} de {treinos.Meta}.");
        else if (treinos.Meta > 0 && !emAndamento && treinos.Feitos < treinos.Meta - 1)
            atencao.Add($"Foram {treinos.Feitos} de {treinos.Meta} treinos. Planeje os dias da próxima semana na agenda.");

        if (agua.DiasNaMeta >= 5)
            destaques.Add($"Meta de água em {agua.DiasNaMeta} dias.");
        else if (!emAndamento && agua.DiasNaMeta <= 2)
            atencao.Add("A água ficou abaixo da meta na maioria dos dias. Deixe uma garrafa sempre à vista.");

        if (sono.MediaHoras is >= 7)
            destaques.Add($"Dormiu em média {sono.MediaHoras.Value.ToString("0.#", PtBr)} h por noite.");
        else if (sono.MediaHoras is < 6.5m)
            atencao.Add($"O sono ficou em {sono.MediaHoras.Value.ToString("0.#", PtBr)} h por noite. Tente adiantar a hora de deitar.");

        if (alimentacao is { MediaProteinaG: { } mp, MetaProteinaG: { } metaP })
        {
            if (mp >= metaP * 0.9)
                destaques.Add($"Proteína em dia: média de {mp} g (meta {metaP} g).");
            // Com a semana começando e poucos dias no diário, a média ainda não diz muito.
            else if (mp < metaP * 0.7 && (!emAndamento || alimentacao.DiasRegistrados >= 3))
                atencao.Add($"A proteína ficou em {mp} g por dia, abaixo da meta de {metaP} g.");
        }

        if (alimentacao.DiasRegistrados >= 5)
            destaques.Add($"Registrou a alimentação em {alimentacao.DiasRegistrados} dias.");
        else if (!emAndamento && alimentacao.DiasRegistrados == 0)
            atencao.Add("Nenhum dia com o diário de refeições. Registrar ajuda a entender o que funciona.");

        if (peso.Variacao is { } v && m.Objetivo is { } objetivo)
        {
            var noRumo = objetivo switch
            {
                Objetivo.Emagrecer => v < 0,
                Objetivo.GanharMassa => v > 0,
                _ => Math.Abs(v) <= 0.5m,
            };
            if (noRumo)
                destaques.Add($"Peso no rumo do objetivo: {(v > 0 ? "+" : "")}{v.ToString("0.#", PtBr)} kg na semana.");
        }

        var primeiroNome = nome.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? nome;
        var mensagem = (destaques.Count, emAndamento) switch
        {
            (>= 3, _) => $"{primeiroNome}, que semana! Constância é o que transforma resultado. Continue assim.",
            (>= 1, true) => $"{primeiroNome}, a semana está indo bem. Ainda dá tempo de fechar com chave de ouro.",
            (>= 1, false) => $"{primeiroNome}, boa semana! Escolha um ponto para melhorar na próxima e siga em frente.",
            (_, true) => $"{primeiroNome}, a semana ainda não acabou: um treino, um copo de água e uma refeição registrada já mudam o placar.",
            _ => $"{primeiroNome}, toda semana é um recomeço. Comece pelo mais fácil: água e um treino.",
        };

        return new Resumo(m.De, m.Ate, emAndamento, treinos, agua, sono,
            passos.Count == 0 ? null : (int)passos.Average(), alimentacao, peso, destaques, atencao, mensagem);
    }
}
