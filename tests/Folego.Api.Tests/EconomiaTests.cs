using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Folego.Api.Tests;

/// <summary>Custo por treino, economia cozinhando em casa e suplementos.</summary>
public class EconomiaTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private static DateOnly Hoje =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")).DateTime);

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage resposta)
    {
        var texto = await resposta.Content.ReadAsStringAsync();
        Assert.True(resposta.IsSuccessStatusCode, $"{(int)resposta.StatusCode}: {texto}");
        return JsonDocument.Parse(texto).RootElement;
    }

    [Fact]
    public async Task Sem_precos_informados_mostra_so_as_contagens()
    {
        var c = await fabrica.CriarClienteLogadoAsync();

        var economia = await JsonAsync(await c.GetAsync("/api/economia"));

        Assert.Equal(Hoje.ToString("yyyy-MM"), economia.GetProperty("mes").GetString());
        Assert.Equal(JsonValueKind.Null, economia.GetProperty("custoPorTreino").ValueKind);
        Assert.Equal(JsonValueKind.Null, economia.GetProperty("economiaDelivery").ValueKind);
        Assert.Equal(0, economia.GetProperty("totalSuplementos").GetDecimal());
    }

    [Fact]
    public async Task Calcula_custo_por_treino_economia_e_suplementos()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        (await c.PutAsJsonAsync("/api/perfil", new
        {
            dataNascimento = "1995-05-10", sexo = "Masculino", alturaCm = 180, pesoKg = 80,
            nivelAtividade = "Moderado", objetivo = "Manter", diasAcademiaPorSemana = 3,
        })).EnsureSuccessStatusCode();
        await JsonAsync(await c.PutAsJsonAsync("/api/economia/config", new { mensalidadeAcademia = 120, precoDelivery = 45.5m, custoRefeicaoCasa = 15 }));

        // 2 treinos terminados.
        var plano = await JsonAsync(await c.PostAsJsonAsync("/api/treino/gerar", new { }));
        var fichaId = plano.GetProperty("fichas")[0].GetProperty("id").GetInt32();
        for (var i = 0; i < 2; i++)
        {
            var id = (await JsonAsync(await c.PostAsJsonAsync("/api/treino/sessoes", new { fichaId }))).GetProperty("id").GetInt32();
            (await c.PostAsJsonAsync($"/api/treino/sessoes/{id}/series", new { exercicioSlug = "supino-reto-barra", cargaKg = 20, repeticoes = 10 })).EnsureSuccessStatusCode();
            (await c.PostAsync($"/api/treino/sessoes/{id}/finalizar", null)).EnsureSuccessStatusCode();
        }

        // Almoço com 2 itens + jantar = 2 refeições em casa; o lanche não conta.
        (await c.PostAsJsonAsync("/api/diario", new { refeicao = "Almoco", alimentoId = 1, gramas = 100 })).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/diario", new { refeicao = "Almoco", alimentoId = 3, gramas = 100 })).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/diario", new { refeicao = "Jantar", alimentoId = 1, gramas = 100 })).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/diario", new { refeicao = "Lanche", alimentoId = 182, gramas = 90 })).EnsureSuccessStatusCode();

        await JsonAsync(await c.PostAsJsonAsync("/api/economia/suplementos", new { descricao = "Whey", valor = 129.9m }));
        await JsonAsync(await c.PostAsJsonAsync("/api/economia/suplementos", new { descricao = "Creatina", valor = 60 }));

        var economia = await JsonAsync(await c.GetAsync("/api/economia"));

        Assert.Equal(2, economia.GetProperty("treinosNoMes").GetInt32());
        Assert.Equal(60m, economia.GetProperty("custoPorTreino").GetDecimal());
        Assert.Equal(2, economia.GetProperty("refeicoesEmCasa").GetInt32());
        Assert.Equal(61m, economia.GetProperty("economiaDelivery").GetDecimal()); // (45,50 − 15) × 2
        Assert.Equal(189.9m, economia.GetProperty("totalSuplementos").GetDecimal());
        Assert.Equal(2, economia.GetProperty("suplementos").GetArrayLength());
    }

    [Fact]
    public async Task Valores_invalidos_e_isolamento()
    {
        var c = await fabrica.CriarClienteLogadoAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync("/api/economia/config", new { mensalidadeAcademia = -5 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/economia/suplementos", new { descricao = "", valor = 10 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/economia/suplementos", new { descricao = "Whey", valor = 0 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.GetAsync("/api/economia?mes=2026-13")).StatusCode);

        var gasto = await JsonAsync(await c.PostAsJsonAsync("/api/economia/suplementos", new { descricao = "Whey", valor = 100 }));
        var outra = await fabrica.CriarClienteLogadoAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await outra.DeleteAsync($"/api/economia/suplementos/{gasto.GetProperty("id").GetInt32()}")).StatusCode);
        Assert.Equal(0, (await JsonAsync(await outra.GetAsync("/api/economia"))).GetProperty("totalSuplementos").GetDecimal());
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/economia/suplementos/{gasto.GetProperty("id").GetInt32()}")).StatusCode);
    }
}
