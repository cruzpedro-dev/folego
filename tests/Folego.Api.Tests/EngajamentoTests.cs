using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Folego.Api.Engajamento;
using Folego.Api.Nutricao;
using Folego.Api.Perfis;

namespace Folego.Api.Tests;

/// <summary>Dicas do dia e resumo semanal (regras e API).</summary>
public class EngajamentoTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    // Domingo, 29/11/2026; a semana vai de segunda 23/11 até 29/11.
    private static readonly DateOnly Hoje = new(2026, 11, 29);
    private static readonly DateOnly Segunda = new(2026, 11, 23);

    private static MetricasDia Dia(DateOnly d, int agua = 0, decimal? sono = null, int? passos = null, int itens = 0,
        double kcal = 0, double proteina = 0, double fibra = 0, int treinos = 0) =>
        new(d, agua, sono, passos, itens, kcal, proteina, fibra, treinos, 0);

    private static Metricas Cenario(
        Func<DateOnly, MetricasDia>? dia = null, bool temPerfil = true, Objetivo? objetivo = Objetivo.Emagrecer,
        bool planoTreino = true, int diasTreino = 3, bool checkinPendente = false, int sequencia = 0,
        DateOnly? ultimoTreino = null, CheckinNoPeriodo[]? checkins = null, bool vegano = false)
    {
        var dias = Enumerable.Range(0, 7).Select(i => (dia ?? (d => Dia(d)))(Segunda.AddDays(i))).ToList();
        return new Metricas(Segunda, Segunda.AddDays(6), temPerfil, objetivo,
            new RestricoesCardapio(false, vegano, false, false, null),
            new Metas(2500, 2000, 140, diasTreino), dias, checkins ?? [], ultimoTreino, planoTreino, checkinPendente, sequencia);
    }

    private static IReadOnlyList<string> Codigos(Metricas m) => RegrasDicas.Gerar(m, Hoje).Select(d => d.Codigo).ToList();

    // --- Dicas ---

    [Fact]
    public void Sempre_tres_dicas_sem_repetir_categoria_especifica()
    {
        foreach (var m in new[] { Cenario(), Cenario(temPerfil: false, planoTreino: false), Cenario(checkinPendente: true) })
        {
            var dicas = RegrasDicas.Gerar(m, Hoje);

            Assert.Equal(3, dicas.Count);
            var especificas = dicas.Where(d => d.Categoria != CategoriaDica.Geral).Select(d => d.Categoria).ToList();
            Assert.Equal(especificas.Count, especificas.Distinct().Count());
            Assert.Equal(3, dicas.Select(d => d.Codigo).Distinct().Count());
        }
    }

    [Fact]
    public void Sem_perfil_a_primeira_dica_e_completar_o_perfil()
    {
        var dicas = RegrasDicas.Gerar(Cenario(temPerfil: false, planoTreino: false), Hoje);

        Assert.Equal("perfil", dicas[0].Codigo);
    }

    [Fact]
    public void Checkin_pendente_vem_em_destaque()
    {
        Assert.Equal("checkin", RegrasDicas.Gerar(Cenario(checkinPendente: true), Hoje)[0].Codigo);
    }

    [Fact]
    public void Pouca_agua_ontem_gera_dica_de_agua_com_os_numeros()
    {
        var m = Cenario(d => d == Hoje.AddDays(-1) ? Dia(d, agua: 1000) : Dia(d));

        var agua = RegrasDicas.Gerar(m, Hoje).Single(d => d.Categoria == CategoriaDica.Agua);

        Assert.Contains("1 de 2,5 litros", agua.Texto);
    }

    [Fact]
    public void Proteina_baixa_sugere_fontes_que_respeitam_o_vegano()
    {
        var m = Cenario(d => d == Hoje.AddDays(-1) ? Dia(d, itens: 5, kcal: 1900, proteina: 50, fibra: 25) : Dia(d), vegano: true);

        var dica = RegrasDicas.Gerar(m, Hoje).Single(d => d.Codigo == "proteina-baixa");

        Assert.Contains("tofu", dica.Texto);
        Assert.DoesNotContain("frango", dica.Texto);
    }

    [Fact]
    public void Sono_curto_e_semana_sem_treino_aparecem()
    {
        var m = Cenario(d => d == Hoje.AddDays(-1) ? Dia(d, sono: 5.5m) : Dia(d), ultimoTreino: Hoje.AddDays(-9));

        var codigos = Codigos(m);

        Assert.Contains("sono-pouco", codigos);
        Assert.True(codigos.Contains("treino-parado") || codigos.Contains("treino-atrasado"));
    }

    [Fact]
    public void Meta_de_treinos_cumprida_vira_parabens()
    {
        var m = Cenario(d => d.Day is 23 or 25 or 27 ? Dia(d, treinos: 1) : Dia(d), ultimoTreino: new DateOnly(2026, 11, 27));

        Assert.Contains("treino-meta", Codigos(m));
    }

    [Fact]
    public void Dicas_nao_culpam_quando_passa_das_calorias()
    {
        var m = Cenario(d => d == Hoje.AddDays(-1) ? Dia(d, itens: 6, kcal: 2600, proteina: 150, fibra: 30) : Dia(d));

        var dica = RegrasDicas.Gerar(m, Hoje).Single(d => d.Codigo == "kcal-acima");

        Assert.Contains("Sem culpa", dica.Texto);
    }

    // --- Resumo ---

    [Fact]
    public void Semana_boa_tem_destaques_e_mensagem_de_parabens()
    {
        var m = Cenario(
            d => Dia(d, agua: 2600, sono: 7.5m, itens: 6, kcal: 1950, proteina: 135, treinos: d.Day is 23 or 25 or 27 ? 1 : 0),
            checkins: [new(Segunda, 80m), new(Hoje, 79.4m)]);

        var resumo = ResumoSemanal.Montar(m, Hoje.AddDays(1), "Pedro Nunes");

        Assert.False(resumo.EmAndamento);
        Assert.Equal(3, resumo.Treinos.Feitos);
        Assert.Equal(7, resumo.Agua.DiasNaMeta);
        Assert.Equal(7.5m, resumo.Sono.MediaHoras);
        Assert.Equal(-0.6m, resumo.Peso.Variacao);
        Assert.True(resumo.Destaques.Count >= 3);
        Assert.Empty(resumo.Atencao);
        Assert.StartsWith("Pedro, que semana!", resumo.Mensagem);
    }

    [Fact]
    public void Semana_fraca_aponta_o_que_melhorar_sem_culpa()
    {
        var m = Cenario(d => Dia(d, agua: 800, sono: 5.5m));

        var resumo = ResumoSemanal.Montar(m, Hoje.AddDays(1), "Ana");

        Assert.Empty(resumo.Destaques);
        Assert.Contains(resumo.Atencao, a => a.Contains("treinos"));
        Assert.Contains(resumo.Atencao, a => a.Contains("água"));
        Assert.Contains(resumo.Atencao, a => a.Contains("sono"));
        Assert.Contains("recomeço", resumo.Mensagem);
    }

    [Fact]
    public void Semana_em_andamento_conta_so_ate_hoje()
    {
        var m = Cenario(d => Dia(d, agua: 3000));

        var resumo = ResumoSemanal.Montar(m, new DateOnly(2026, 11, 25), "Ana"); // quarta

        Assert.True(resumo.EmAndamento);
        Assert.Equal(3, resumo.Agua.DiasNaMeta); // seg, ter, qua
    }

    [Fact]
    public void Comeco_de_semana_com_pouco_diario_nao_reclama_de_proteina()
    {
        var m = Cenario(d => d == Segunda ? Dia(d, itens: 2, kcal: 400, proteina: 10) : Dia(d));

        var resumo = ResumoSemanal.Montar(m, Segunda, "Ana");

        Assert.DoesNotContain(resumo.Atencao, a => a.Contains("proteína"));
    }

    // --- API ---

    [Fact]
    public async Task Dicas_e_resumo_pela_API()
    {
        var c = await fabrica.CriarClienteLogadoAsync();

        var semPerfil = JsonDocument.Parse(await c.GetStringAsync("/api/dicas")).RootElement;
        Assert.Equal("perfil", semPerfil.GetProperty("dicas")[0].GetProperty("codigo").GetString());

        (await c.PutAsJsonAsync("/api/perfil", new
        {
            dataNascimento = "1995-05-10", sexo = "Feminino", alturaCm = 165, pesoKg = 60,
            nivelAtividade = "Leve", objetivo = "Manter", diasAcademiaPorSemana = 3,
        })).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/habitos/agua", new { ml = 2500 })).EnsureSuccessStatusCode();

        var dicas = JsonDocument.Parse(await c.GetStringAsync("/api/dicas")).RootElement.GetProperty("dicas");
        Assert.Equal(3, dicas.GetArrayLength());
        Assert.Equal("checkin", dicas[0].GetProperty("codigo").GetString());

        var resumo = JsonDocument.Parse(await c.GetStringAsync("/api/resumo-semanal")).RootElement;
        Assert.True(resumo.GetProperty("emAndamento").GetBoolean());
        Assert.Equal(1, resumo.GetProperty("agua").GetProperty("diasNaMeta").GetInt32());
        Assert.StartsWith("Pessoa", resumo.GetProperty("mensagem").GetString());

        var anterior = JsonDocument.Parse(await c.GetStringAsync("/api/resumo-semanal?semana=anterior")).RootElement;
        Assert.False(anterior.GetProperty("emAndamento").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, (await c.GetAsync("/api/resumo-semanal?semana=proxima")).StatusCode);
    }
}
