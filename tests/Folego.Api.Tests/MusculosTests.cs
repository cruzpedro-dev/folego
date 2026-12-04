using System.Net.Http.Json;
using System.Text.Json;
using Folego.Api.Treinos;

namespace Folego.Api.Tests;

/// <summary>Músculos trabalhados (dados para o corpo 3D).</summary>
public class MusculosTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private static MusculoSemana De(IReadOnlyList<MusculoSemana> lista, Musculo m) => lista.Single(x => x.Musculo == m);

    [Fact]
    public void Serie_conta_1_no_principal_e_meio_nos_secundarios()
    {
        // Supino reto: peitoral (principal), tríceps e ombros (secundários).
        var lista = AnaliseMusculos.Calcular(Enumerable.Repeat(new SerieMusculo("supino-reto-barra", 40, 10), 4));

        Assert.Equal(4, De(lista, Musculo.Peitoral).Series);
        Assert.Equal(1600m, De(lista, Musculo.Peitoral).VolumeKg);
        Assert.Equal(2, De(lista, Musculo.Triceps).Series);
        Assert.Equal(StatusMusculo.Treinado, De(lista, Musculo.Peitoral).Status);
        Assert.Equal(StatusMusculo.Pouco, De(lista, Musculo.Triceps).Status);
        Assert.Equal(StatusMusculo.Esquecido, De(lista, Musculo.Panturrilhas).Status);
        Assert.Equal(Enum.GetValues<Musculo>().Length, lista.Count);
    }

    [Theory]
    [InlineData(0, StatusMusculo.Esquecido)]
    [InlineData(2, StatusMusculo.Pouco)]
    [InlineData(4, StatusMusculo.Treinado)]
    [InlineData(20, StatusMusculo.Treinado)]
    [InlineData(21, StatusMusculo.Muito)]
    public void Faixas_de_status(double series, StatusMusculo status) =>
        Assert.Equal(status, AnaliseMusculos.Status(series));

    [Fact]
    public void Peso_corporal_conta_series_mas_nao_volume()
    {
        var lista = AnaliseMusculos.Calcular([new SerieMusculo("flexao-de-bracos", 0, 15)]);

        Assert.Equal(1, De(lista, Musculo.Peitoral).Series);
        Assert.Equal(0m, De(lista, Musculo.Peitoral).VolumeKg);
    }

    [Fact]
    public async Task Musculos_pela_API_so_com_treinos_terminados()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        (await c.PutAsJsonAsync("/api/perfil", new
        {
            dataNascimento = "1995-05-10", sexo = "Masculino", alturaCm = 180, pesoKg = 80,
            nivelAtividade = "Moderado", objetivo = "Manter", diasAcademiaPorSemana = 3,
        })).EnsureSuccessStatusCode();
        var plano = JsonDocument.Parse(await (await c.PostAsJsonAsync("/api/treino/gerar", new { })).Content.ReadAsStringAsync()).RootElement;
        var fichaId = plano.GetProperty("fichas")[0].GetProperty("id").GetInt32();
        var sessao = JsonDocument.Parse(await (await c.PostAsJsonAsync("/api/treino/sessoes", new { fichaId })).Content.ReadAsStringAsync()).RootElement;
        var id = sessao.GetProperty("id").GetInt32();
        for (var i = 0; i < 4; i++)
            (await c.PostAsJsonAsync($"/api/treino/sessoes/{id}/series", new { exercicioSlug = "agachamento-livre", cargaKg = 60, repeticoes = 10 })).EnsureSuccessStatusCode();

        string Status(JsonElement r, string musculo) =>
            r.GetProperty("musculos").EnumerateArray().Single(m => m.GetProperty("musculo").GetString() == musculo).GetProperty("status").GetString()!;

        var aberto = JsonDocument.Parse(await c.GetStringAsync("/api/treino/musculos")).RootElement;
        Assert.Equal("Esquecido", Status(aberto, "Quadriceps")); // treino ainda não terminado

        (await c.PostAsync($"/api/treino/sessoes/{id}/finalizar", null)).EnsureSuccessStatusCode();
        var depois = JsonDocument.Parse(await c.GetStringAsync("/api/treino/musculos")).RootElement;
        Assert.Equal("Treinado", Status(depois, "Quadriceps"));
        Assert.Equal("Pouco", Status(depois, "Gluteos"));
        Assert.Contains("Peitoral", depois.GetProperty("esquecidos").ToString());
    }
}
