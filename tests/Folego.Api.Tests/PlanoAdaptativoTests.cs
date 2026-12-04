using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Folego.Api.Perfis;

namespace Folego.Api.Tests;

/// <summary>Tendência do peso, ajuste automático da meta e check-ins pela API.</summary>
public class PlanoAdaptativoTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private static readonly DateOnly Hoje = new(2026, 11, 30);

    private static PesoNaData[] Pesos(params double[] porSemana) =>
        porSemana.Select((p, i) => new PesoNaData(Hoje.AddDays(-7 * (porSemana.Length - 1 - i)), p)).ToArray();

    // --- Regras (sem banco) ---

    [Fact]
    public void Precisa_de_duas_semanas_de_checkins()
    {
        Assert.False(PlanoAdaptativo.Analisar(Objetivo.Emagrecer, Pesos(80), Hoje).DadosSuficientes);
        Assert.False(PlanoAdaptativo.Analisar(Objetivo.Emagrecer, Pesos(80, 79), Hoje).DadosSuficientes); // só 7 dias
        Assert.True(PlanoAdaptativo.Analisar(Objetivo.Emagrecer, Pesos(80, 79.5, 79), Hoje).DadosSuficientes);
    }

    [Fact]
    public void Checkins_antigos_ficam_fora_da_janela()
    {
        var antigos = new[] { new PesoNaData(Hoje.AddDays(-60), 90), new PesoNaData(Hoje.AddDays(-50), 85) };

        Assert.False(PlanoAdaptativo.Analisar(Objetivo.Emagrecer, antigos, Hoje).DadosSuficientes);
    }

    [Fact]
    public void Inclinacao_da_reta()
    {
        // 80 → 78,8 → 77,6 em 14 dias = −1,2 kg por semana.
        Assert.Equal(-1.2 / 7, PlanoAdaptativo.Inclinacao(Pesos(80, 78.8, 77.6)), 6);
    }

    [Theory]
    [InlineData(Objetivo.Emagrecer, new[] { 80, 78.8, 77.6 }, 150)] // −1,5%/sem: rápido demais
    [InlineData(Objetivo.Emagrecer, new[] { 80, 80.1, 80.0 }, -100)] // parado
    [InlineData(Objetivo.Emagrecer, new[] { 80, 79.6, 79.2 }, 0)] // −0,5%/sem: ok
    [InlineData(Objetivo.GanharMassa, new[] { 70, 70.6, 71.2 }, -100)] // +0,85%/sem: rápido demais
    [InlineData(Objetivo.GanharMassa, new[] { 70, 70, 70.05 }, 100)] // não sobe
    [InlineData(Objetivo.GanharMassa, new[] { 70, 70.15, 70.3 }, 0)] // +0,2%/sem: ok
    [InlineData(Objetivo.Manter, new[] { 70, 70.3, 70.6 }, -100)] // subindo
    [InlineData(Objetivo.Saude, new[] { 70, 69.7, 69.4 }, 100)] // descendo
    [InlineData(Objetivo.Manter, new[] { 70, 70.1, 70 }, 0)] // estável
    public void Ajuste_pela_tendencia(Objetivo objetivo, double[] pesos, int delta)
    {
        var analise = PlanoAdaptativo.Analisar(objetivo, Pesos(pesos), Hoje);

        Assert.True(analise.DadosSuficientes);
        Assert.Equal(delta, analise.DeltaKcal);
        Assert.False(string.IsNullOrWhiteSpace(analise.Mensagem));
    }

    [Fact]
    public void Ajuste_total_fica_entre_menos_e_mais_500()
    {
        Assert.Equal(500, PlanoAdaptativo.NovoAjuste(450, 150));
        Assert.Equal(-500, PlanoAdaptativo.NovoAjuste(-450, -100));
        Assert.Equal(50, PlanoAdaptativo.NovoAjuste(-100, 150));
    }

    [Fact]
    public void Calculadora_soma_o_ajuste_mas_respeita_o_minimo()
    {
        var baseDados = new DadosCalculo(30, Sexo.Masculino, 180, 80, NivelAtividade.Moderado, Objetivo.Emagrecer);

        var semAjuste = CalculadoraPlano.Calcular(baseDados).Plano!;
        var comAjuste = CalculadoraPlano.Calcular(baseDados with { AjusteKcal = 150 }).Plano!;
        var exagerado = CalculadoraPlano.Calcular(baseDados with { AjusteKcal = -2000 }).Plano!;

        Assert.Equal(semAjuste.MetaKcal + 150, comAjuste.MetaKcal);
        Assert.Contains(comAjuste.Avisos, a => a.Contains("+150 kcal"));
        Assert.Equal(semAjuste.TmbKcal, exagerado.MetaKcal); // nunca abaixo da TMB
    }

    // --- API ---

    private static DateOnly HojeBrasil =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")).DateTime);

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage resposta)
    {
        var texto = await resposta.Content.ReadAsStringAsync();
        Assert.True(resposta.IsSuccessStatusCode, $"{(int)resposta.StatusCode}: {texto}");
        return JsonDocument.Parse(texto).RootElement;
    }

    private static Task<HttpResponseMessage> CheckinAsync(HttpClient c, int diasAtras, decimal peso) =>
        c.PostAsJsonAsync("/api/checkins", new { data = HojeBrasil.AddDays(-diasAtras).ToString("yyyy-MM-dd"), pesoKg = peso });

    private static object Perfil(string objetivo) => new
    {
        dataNascimento = "1995-05-10", sexo = "Masculino", alturaCm = 180, pesoKg = 80,
        nivelAtividade = "Moderado", objetivo, diasAcademiaPorSemana = 3,
    };

    [Fact]
    public async Task Sem_perfil_nao_faz_checkin()
    {
        var c = await fabrica.CriarClienteLogadoAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await CheckinAsync(c, 0, 80)).StatusCode);
    }

    [Fact]
    public async Task Perdendo_rapido_demais_aumenta_a_meta_uma_vez_por_semana()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        (await c.PutAsJsonAsync("/api/perfil", Perfil("Emagrecer"))).EnsureSuccessStatusCode();
        var antes = (await JsonAsync(await c.GetAsync("/api/perfil/plano"))).GetProperty("plano").GetProperty("metaKcal").GetInt32();

        await JsonAsync(await CheckinAsync(c, 14, 80));
        var segunda = await JsonAsync(await CheckinAsync(c, 7, 78.8m));
        Assert.False(segunda.GetProperty("analise").GetProperty("dadosSuficientes").GetBoolean());

        var terceira = await JsonAsync(await CheckinAsync(c, 0, 77.6m));
        Assert.Equal(150, terceira.GetProperty("ajusteAtualKcal").GetInt32());
        Assert.Equal(1, terceira.GetProperty("ajustes").GetArrayLength());
        Assert.False(terceira.GetProperty("checkinPendente").GetBoolean());
        Assert.Equal(HojeBrasil.AddDays(7).ToString("yyyy-MM-dd"), terceira.GetProperty("proximoCheckin").GetString());

        // O peso do perfil acompanha o último check-in, e a meta já vem com o ajuste.
        var perfil = await JsonAsync(await c.GetAsync("/api/perfil"));
        Assert.Equal(77.6m, perfil.GetProperty("pesoKg").GetDecimal());
        var plano = (await JsonAsync(await c.GetAsync("/api/perfil/plano"))).GetProperty("plano");
        Assert.Contains("+150 kcal", plano.GetProperty("avisos").ToString());
        Assert.NotEqual(antes, plano.GetProperty("metaKcal").GetInt32());

        // Corrigir o check-in de hoje não gera um segundo ajuste na mesma semana.
        var corrigido = await JsonAsync(await CheckinAsync(c, 0, 77.4m));
        Assert.Equal(150, corrigido.GetProperty("ajusteAtualKcal").GetInt32());
        Assert.Equal(3, corrigido.GetProperty("checkins").GetArrayLength());
    }

    [Fact]
    public async Task Trocar_de_objetivo_zera_o_ajuste()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        (await c.PutAsJsonAsync("/api/perfil", Perfil("Emagrecer"))).EnsureSuccessStatusCode();
        await JsonAsync(await CheckinAsync(c, 14, 80));
        await JsonAsync(await CheckinAsync(c, 7, 80.1m));
        var parado = await JsonAsync(await CheckinAsync(c, 0, 80));
        Assert.Equal(-100, parado.GetProperty("ajusteAtualKcal").GetInt32());

        (await c.PutAsJsonAsync("/api/perfil", Perfil("Manter"))).EnsureSuccessStatusCode();

        Assert.Equal(0, (await JsonAsync(await c.GetAsync("/api/checkins"))).GetProperty("ajusteAtualKcal").GetInt32());
    }

    [Fact]
    public async Task Checkin_invalido_e_apagar()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        (await c.PutAsJsonAsync("/api/perfil", Perfil("Manter"))).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.BadRequest, (await CheckinAsync(c, 0, 10)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CheckinAsync(c, -1, 80)).StatusCode); // amanhã

        var feito = await JsonAsync(await CheckinAsync(c, 0, 80));
        var id = feito.GetProperty("checkins")[0].GetProperty("id").GetInt32();
        var outra = await fabrica.CriarClienteLogadoAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await outra.DeleteAsync($"/api/checkins/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/checkins/{id}")).StatusCode);
        Assert.True((await JsonAsync(await c.GetAsync("/api/checkins"))).GetProperty("checkinPendente").GetBoolean());
    }
}
