using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Folego.Api.Tests;

/// <summary>Calendário do mês juntando treino, check-in, hábitos e diário.</summary>
public class CalendarioTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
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
    public async Task Mes_mostra_o_que_foi_feito_em_cada_dia()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        (await c.PutAsJsonAsync("/api/perfil", new
        {
            dataNascimento = "1995-05-10", sexo = "Feminino", alturaCm = 165, pesoKg = 60,
            nivelAtividade = "Leve", objetivo = "Manter", diasAcademiaPorSemana = 3,
        })).EnsureSuccessStatusCode();

        // Treino terminado hoje.
        var plano = await JsonAsync(await c.PostAsJsonAsync("/api/treino/gerar", new { }));
        var fichaId = plano.GetProperty("fichas")[0].GetProperty("id").GetInt32();
        var sessao = await JsonAsync(await c.PostAsJsonAsync("/api/treino/sessoes", new { fichaId }));
        var sessaoId = sessao.GetProperty("id").GetInt32();
        (await c.PostAsJsonAsync($"/api/treino/sessoes/{sessaoId}/series", new { exercicioSlug = "supino-reto-barra", cargaKg = 20, repeticoes = 10 })).EnsureSuccessStatusCode();
        (await c.PostAsync($"/api/treino/sessoes/{sessaoId}/finalizar", null)).EnsureSuccessStatusCode();

        // Check-in, água acima da meta (2,1 L para 60 kg) e uma refeição hoje.
        (await c.PostAsJsonAsync("/api/checkins", new { pesoKg = 60 })).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/habitos/agua", new { ml = 2500 })).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/diario", new { refeicao = "Almoco", alimentoId = 1, gramas = 100 })).EnsureSuccessStatusCode();

        var calendario = await JsonAsync(await c.GetAsync($"/api/calendario?mes={Hoje:yyyy-MM}"));
        var dias = calendario.GetProperty("dias");
        var dia = dias.EnumerateArray().Single(d => d.GetProperty("data").GetString() == Hoje.ToString("yyyy-MM-dd"));

        Assert.Equal(DateTime.DaysInMonth(Hoje.Year, Hoje.Month), dias.GetArrayLength());
        Assert.Equal(1, dia.GetProperty("treinos").GetInt32());
        Assert.Equal("A", dia.GetProperty("letrasTreino")[0].GetString());
        Assert.True(dia.GetProperty("checkin").GetBoolean());
        Assert.True(dia.GetProperty("bateuAgua").GetBoolean());
        Assert.Equal(124, dia.GetProperty("kcal").GetInt32()); // 100 g de arroz integral cozido
        Assert.Equal(1, calendario.GetProperty("resumo").GetProperty("treinos").GetInt32());
        Assert.Equal(2100, calendario.GetProperty("metaAguaMl").GetInt32());
    }

    [Fact]
    public async Task Mes_vazio_e_formato_invalido()
    {
        var c = await fabrica.CriarClienteLogadoAsync();

        var vazio = await JsonAsync(await c.GetAsync("/api/calendario?mes=2026-02"));
        Assert.Equal(28, vazio.GetProperty("dias").GetArrayLength());
        Assert.Equal(0, vazio.GetProperty("resumo").GetProperty("treinos").GetInt32());

        Assert.Equal(HttpStatusCode.BadRequest, (await c.GetAsync("/api/calendario?mes=fevereiro")).StatusCode);
    }
}
