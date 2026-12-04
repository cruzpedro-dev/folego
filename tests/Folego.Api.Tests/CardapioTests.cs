using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Folego.Api.Nutricao;

namespace Folego.Api.Tests;

/// <summary>Sugestão de cardápio do dia (regras, restrições, metas e registro no diário).</summary>
public class CardapioTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private static readonly DateOnly Dia = new(2026, 11, 30);

    private static IEnumerable<Alimento> Alimentos(IReadOnlyList<RefeicaoCardapio> cardapio) =>
        cardapio.SelectMany(r => r.Itens).Select(i => i.Alimento);

    [Fact]
    public void Todos_os_alimentos_do_cardapio_existem_na_TACO()
    {
        Assert.All(GeradorCardapio.IdsUsados, id => Assert.NotNull(CatalogoAlimentos.Buscar(id)));
    }

    [Theory]
    [InlineData(1500)]
    [InlineData(2000)]
    [InlineData(2600)]
    public void Total_fica_perto_da_meta(int meta)
    {
        var cardapio = GeradorCardapio.Gerar(meta, Dia, RestricoesCardapio.Nenhuma);
        var total = cardapio.Sum(r => r.Totais.Kcal);

        Assert.Equal(5, cardapio.Count);
        Assert.InRange(total, meta * 0.85, meta * 1.15);
    }

    [Fact]
    public void Porcoes_continuam_razoaveis_mesmo_com_meta_alta_e_restricoes()
    {
        var vegano = new RestricoesCardapio(false, true, false, false, null);

        foreach (var restricoes in new[] { RestricoesCardapio.Nenhuma, vegano })
        {
            for (var i = 0; i < 14; i++)
            {
                var itens = GeradorCardapio.Gerar(3200, Dia.AddDays(i), restricoes).SelectMany(r => r.Itens).ToList();
                Assert.All(itens, item => Assert.InRange(item.Gramas, 10, 400));
                // Proteínas (carne, peixe, ovo, tofu) no máximo 1,5× a porção-base.
                Assert.All(itens.Where(item => item.Alimento.Grupo is "Carnes e derivados" or "Pescados e frutos do mar"
                    || item.Alimento.Nome.Contains("tofu")), item => Assert.True(item.Gramas <= 225, $"{item.Alimento.Nome}: {item.Gramas} g"));
            }
        }
    }

    [Fact]
    public void Muda_de_um_dia_para_o_outro_e_almoco_difere_do_jantar()
    {
        var hoje = GeradorCardapio.Gerar(2000, Dia, RestricoesCardapio.Nenhuma);
        var amanha = GeradorCardapio.Gerar(2000, Dia.AddDays(1), RestricoesCardapio.Nenhuma);

        Assert.NotEqual(Alimentos(hoje).Select(a => a.Id), Alimentos(amanha).Select(a => a.Id));
        var almoco = hoje.Single(r => r.Refeicao == Refeicao.Almoco).Itens.Select(i => i.Alimento.Id);
        var jantar = hoje.Single(r => r.Refeicao == Refeicao.Jantar).Itens.Select(i => i.Alimento.Id);
        Assert.NotEqual(almoco, jantar);
    }

    [Fact]
    public void Mesmo_dia_da_o_mesmo_cardapio()
    {
        var a = GeradorCardapio.Gerar(2000, Dia, RestricoesCardapio.Nenhuma);
        var b = GeradorCardapio.Gerar(2000, Dia, RestricoesCardapio.Nenhuma);

        Assert.Equal(Alimentos(a).Select(x => x.Id), Alimentos(b).Select(x => x.Id));
    }

    [Fact]
    public void Vegano_sem_carne_peixe_ovo_nem_laticinio_em_varios_dias()
    {
        var vegano = new RestricoesCardapio(false, true, false, false, null);

        for (var i = 0; i < 14; i++)
        {
            var itens = Alimentos(GeradorCardapio.Gerar(2000, Dia.AddDays(i), vegano)).ToList();
            Assert.DoesNotContain(itens, a => a.Grupo is "Carnes e derivados" or "Pescados e frutos do mar" or "Ovos e derivados" or "Leite e derivados");
            Assert.DoesNotContain(itens, a => a.Nome.Contains("manteiga", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void Sem_gluten_e_sem_lactose_e_alergias()
    {
        var r = new RestricoesCardapio(false, false, true, true, "amendoim, sardinha");

        for (var i = 0; i < 14; i++)
        {
            var nomes = Alimentos(GeradorCardapio.Gerar(2000, Dia.AddDays(i), r)).Select(a => CatalogoAlimentos.Normalizar(a.Nome)).ToList();
            Assert.DoesNotContain(nomes, n => n.Contains("trigo") || n.Contains("aveia") || n.StartsWith("pao"));
            Assert.DoesNotContain(nomes, n => n.Contains("queijo") && !n.Contains("tofu") || n.Contains("iogurte") || n.Contains("manteiga"));
            Assert.DoesNotContain(nomes, n => n.Contains("amendoim") || n.Contains("sardinha"));
        }
    }

    [Fact]
    public void Tofu_nao_conta_como_laticinio()
    {
        var tofu = CatalogoAlimentos.Buscar(584)!;

        Assert.True(GeradorCardapio.Permitido(tofu, new RestricoesCardapio(false, true, true, false, null), []));
    }

    // --- API ---

    private static object Perfil(bool vegano = false, bool condicao = false) => new
    {
        dataNascimento = "1995-05-10", sexo = "Feminino", alturaCm = 165, pesoKg = 62,
        nivelAtividade = "Leve", objetivo = "Manter", diasAcademiaPorSemana = 3, vegano, condicaoSaudeDieta = condicao,
    };

    [Fact]
    public async Task Cardapio_pela_API_e_registrar_uma_refeicao_no_diario()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        (await c.PutAsJsonAsync("/api/perfil", Perfil())).EnsureSuccessStatusCode();

        var resposta = await c.GetAsync("/api/cardapio");
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var cardapio = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(5, cardapio.GetProperty("refeicoes").GetArrayLength());
        var almoco = cardapio.GetProperty("refeicoes").EnumerateArray().First(r => r.GetProperty("refeicao").GetString() == "Almoco");

        var registrar = await c.PostAsJsonAsync("/api/cardapio/registrar", new { refeicao = "Almoco" });
        Assert.Equal(HttpStatusCode.OK, registrar.StatusCode);
        var diario = JsonDocument.Parse(await registrar.Content.ReadAsStringAsync()).RootElement;
        var noDiario = diario.GetProperty("refeicoes").EnumerateArray().First(r => r.GetProperty("refeicao").GetString() == "Almoco");
        Assert.Equal(almoco.GetProperty("itens").GetArrayLength(), noDiario.GetProperty("itens").GetArrayLength());
        Assert.Equal(almoco.GetProperty("totais").GetProperty("kcal").GetDouble(), noDiario.GetProperty("totais").GetProperty("kcal").GetDouble(), 1);
    }

    [Fact]
    public async Task Sem_perfil_ou_com_plano_bloqueado_nao_sugere()
    {
        var semPerfil = await fabrica.CriarClienteLogadoAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await semPerfil.GetAsync("/api/cardapio")).StatusCode);

        var bloqueado = await fabrica.CriarClienteLogadoAsync();
        (await bloqueado.PutAsJsonAsync("/api/perfil", Perfil(condicao: true))).EnsureSuccessStatusCode();
        var resposta = await bloqueado.GetAsync("/api/cardapio");
        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Contains("nutricionista", await resposta.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await bloqueado.PostAsJsonAsync("/api/cardapio/registrar", new { refeicao = "Almoco" })).StatusCode);
    }
}
