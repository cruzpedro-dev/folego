using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Folego.Api.Exames;
using Folego.Api.Nutricao;

namespace Folego.Api.Tests;

/// <summary>Exames digitados: status pela faixa do laboratório, histórico, check-up e orientação de dieta.</summary>
public class ExamesTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    // --- Regras ---

    [Theory]
    [InlineData(100d, 70d, 99d, StatusResultado.Acima, false)]
    [InlineData(130d, 70d, 99d, StatusResultado.Acima, true)] // mais de uma largura de faixa acima
    [InlineData(85d, 70d, 99d, StatusResultado.Normal, false)]
    [InlineData(60d, 70d, 99d, StatusResultado.Abaixo, false)]
    [InlineData(5d, 15d, 150d, StatusResultado.Abaixo, false)] // 15 − 135 é negativo: não chega a "muito"
    [InlineData(50d, null, 40d, StatusResultado.Acima, false)]
    [InlineData(70d, null, 40d, StatusResultado.Acima, true)] // > 150% do máximo
    [InlineData(30d, null, null, StatusResultado.SemReferencia, false)]
    public void Avaliacao_pela_faixa_do_laboratorio(double valor, double? min, double? max, StatusResultado status, bool muito)
    {
        var a = RegrasExames.Avaliar((decimal)valor, (decimal?)min, (decimal?)max);

        Assert.Equal(status, a.Status);
        Assert.Equal(muito, a.MuitoAlterado);
    }

    [Fact]
    public void Marcadores_unicos_e_com_orientacao_que_cita_o_medico()
    {
        Assert.Equal(CatalogoMarcadores.Todos.Count, CatalogoMarcadores.Todos.Select(m => m.Slug).Distinct().Count());
        Assert.All(CatalogoMarcadores.Todos, m =>
        {
            Assert.True(m.SeBaixo is not null || m.SeAlto is not null);
            Assert.All(new[] { m.SeBaixo, m.SeAlto }.OfType<Orientacao>(), o => Assert.Contains("médico", o.Texto));
        });
    }

    [Fact]
    public void Alimentos_ricos_em_ferro_respeitam_vegano_e_tiram_o_que_nao_se_come_cru()
    {
        var vegano = new RestricoesCardapio(false, true, false, false, null);

        var todos = RegrasExames.AlimentosRicos(NutrienteTaco.Ferro, RestricoesCardapio.Nenhuma);
        var veganos = RegrasExames.AlimentosRicos(NutrienteTaco.Ferro, vegano);

        Assert.Equal(6, todos.Count);
        Assert.All(todos, a => Assert.DoesNotContain(", cru", a.Nome.Replace("crua", "")));
        Assert.DoesNotContain(veganos, a => a.Grupo is "Carnes e derivados" or "Pescados e frutos do mar" or "Ovos e derivados" or "Leite e derivados");
        Assert.True(todos.Select(a => a.FerroMg).SequenceEqual(todos.Select(a => a.FerroMg).OrderByDescending(x => x)));
    }

    // --- API ---

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage r)
    {
        var texto = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {texto}");
        return JsonDocument.Parse(texto).RootElement;
    }

    private static Task<HttpResponseMessage> ExameAsync(HttpClient c, string data, params object[] resultados) =>
        c.PostAsJsonAsync("/api/exames", new { data, laboratorio = "Lab Teste", resultados });

    [Fact]
    public async Task Exame_com_status_historico_e_checkup()
    {
        var c = await fabrica.CriarClienteLogadoAsync();

        await JsonAsync(await ExameAsync(c, "2025-06-10",
            new { marcador = "glicose", valor = 92, referenciaMin = 70, referenciaMax = 99 }));
        var novo = await JsonAsync(await ExameAsync(c, "2026-06-10",
            new { marcador = "glicose", valor = 104, referenciaMin = 70, referenciaMax = 99 },
            new { marcador = "hdl", valor = 55, referenciaMin = 40 },
            new { marcador = "tsh", valor = 2.1m }));

        var glicose = novo.GetProperty("resultados").EnumerateArray().Single(r => r.GetProperty("marcador").GetString() == "glicose");
        Assert.Equal("Acima", glicose.GetProperty("status").GetString());
        Assert.Equal("mg/dL", glicose.GetProperty("unidade").GetString()); // unidade padrão do catálogo
        var tsh = novo.GetProperty("resultados").EnumerateArray().Single(r => r.GetProperty("marcador").GetString() == "tsh");
        Assert.Equal("SemReferencia", tsh.GetProperty("status").GetString());

        var historico = await JsonAsync(await c.GetAsync("/api/exames/marcadores/glicose/historico"));
        Assert.Equal([92m, 104m], historico.EnumerateArray().Select(p => p.GetProperty("valor").GetDecimal()));

        var lista = await JsonAsync(await c.GetAsync("/api/exames"));
        Assert.Equal(2, lista.GetProperty("exames").GetArrayLength());
        Assert.Equal("2027-06-10", lista.GetProperty("proximoCheckup").GetString());
        Assert.Contains("não faz diagnóstico", lista.GetProperty("aviso").GetString());
    }

    [Fact]
    public async Task Orientacoes_usam_o_resultado_mais_recente_e_sugerem_alimentos()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        (await c.PutAsJsonAsync("/api/perfil", new
        {
            dataNascimento = "1995-05-10", sexo = "Feminino", alturaCm = 165, pesoKg = 60,
            nivelAtividade = "Leve", objetivo = "Manter", diasAcademiaPorSemana = 3, vegetariano = true,
        })).EnsureSuccessStatusCode();

        await JsonAsync(await ExameAsync(c, "2026-01-10", new { marcador = "colesterol-total", valor = 250, referenciaMax = 190 }));
        await JsonAsync(await ExameAsync(c, "2026-09-10",
            new { marcador = "colesterol-total", valor = 180, referenciaMax = 190 }, // normalizou: some das orientações
            new { marcador = "ferritina", valor = 8, referenciaMin = 15, referenciaMax = 150 }));

        var resposta = await JsonAsync(await c.GetAsync("/api/exames/orientacoes"));
        var orientacoes = resposta.GetProperty("orientacoes");

        Assert.Equal(1, orientacoes.GetArrayLength());
        var ferritina = orientacoes[0];
        Assert.Equal("ferritina", ferritina.GetProperty("marcador").GetString());
        Assert.Equal("ferro", ferritina.GetProperty("nutriente").GetString());
        Assert.Contains("médico", ferritina.GetProperty("texto").GetString());
        var alimentos = ferritina.GetProperty("alimentos").EnumerateArray().ToList();
        Assert.NotEmpty(alimentos);
        Assert.All(alimentos, a => Assert.NotEqual("Carnes e derivados", CatalogoAlimentos.Buscar(a.GetProperty("id").GetInt32())!.Grupo));
        Assert.False(resposta.GetProperty("procurarMedico").GetBoolean());
    }

    [Fact]
    public async Task Valor_muito_alterado_pede_para_procurar_o_medico()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        await JsonAsync(await ExameAsync(c, "2026-11-01", new { marcador = "glicose", valor = 180, referenciaMin = 70, referenciaMax = 99 }));

        var resposta = await JsonAsync(await c.GetAsync("/api/exames/orientacoes"));

        Assert.True(resposta.GetProperty("procurarMedico").GetBoolean());
        Assert.True(resposta.GetProperty("orientacoes")[0].GetProperty("muitoAlterado").GetBoolean());
        Assert.StartsWith("Há valor bem fora", resposta.GetProperty("aviso").GetString());
    }

    [Fact]
    public async Task Validacao_e_isolamento()
    {
        var c = await fabrica.CriarClienteLogadoAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await ExameAsync(c, "2026-11-01", new { marcador = "nao-existe", valor = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ExameAsync(c, "2026-11-01", new { marcador = "glicose", valor = 90, referenciaMin = 99, referenciaMax = 70 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ExameAsync(c, "2099-01-01", new { marcador = "glicose", valor = 90 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ExameAsync(c, "2026-11-01",
            new { marcador = "glicose", valor = 90 }, new { marcador = "glicose", valor = 91 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/exames", new { data = "2026-11-01", resultados = Array.Empty<object>() })).StatusCode);

        var exame = await JsonAsync(await ExameAsync(c, "2026-11-01", new { marcador = "glicose", valor = 90 }));
        var id = exame.GetProperty("id").GetInt32();
        var outra = await fabrica.CriarClienteLogadoAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await outra.GetAsync($"/api/exames/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outra.DeleteAsync($"/api/exames/{id}")).StatusCode);
        Assert.Equal(0, (await JsonAsync(await outra.GetAsync("/api/exames/marcadores/glicose/historico"))).GetArrayLength());
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/exames/{id}")).StatusCode);
    }
}
