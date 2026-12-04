using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Folego.Api.Habitos;

namespace Folego.Api.Tests;

/// <summary>Água, sono, passos e sequência de dias.</summary>
public class HabitosTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private static readonly TimeZoneInfo FusoBrasil = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    private static DateOnly Hoje => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, FusoBrasil).DateTime);

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd");

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage resposta)
    {
        var texto = await resposta.Content.ReadAsStringAsync();
        Assert.True(resposta.IsSuccessStatusCode, $"{(int)resposta.StatusCode}: {texto}");
        return JsonDocument.Parse(texto).RootElement;
    }

    private static Task<HttpResponseMessage> AguaAsync(HttpClient client, int ml, DateOnly? data = null) =>
        client.PostAsJsonAsync("/api/habitos/agua", new { ml, data = data is { } d ? Iso(d) : null });

    // --- Regras (sem banco) ---

    [Fact]
    public void Sequencia_conta_ate_hoje_quando_hoje_bateu()
    {
        var hoje = new DateOnly(2026, 11, 30);
        DateOnly[] dias = [hoje, hoje.AddDays(-1), hoje.AddDays(-2), hoje.AddDays(-4)];

        Assert.Equal(3, RegrasHabitos.Sequencia(dias, hoje));
    }

    [Fact]
    public void Sequencia_nao_quebra_se_hoje_ainda_nao_bateu()
    {
        var hoje = new DateOnly(2026, 11, 30);
        DateOnly[] dias = [hoje.AddDays(-1), hoje.AddDays(-2)];

        Assert.Equal(2, RegrasHabitos.Sequencia(dias, hoje));
    }

    [Fact]
    public void Sequencia_zera_se_ontem_nao_bateu()
    {
        var hoje = new DateOnly(2026, 11, 30);

        Assert.Equal(0, RegrasHabitos.Sequencia([hoje.AddDays(-2), hoje.AddDays(-3)], hoje));
        Assert.Equal(0, RegrasHabitos.Sequencia([], hoje));
    }

    // --- API ---

    [Fact]
    public async Task Dia_vazio_e_meta_de_2_litros_sem_perfil()
    {
        var client = await fabrica.CriarClienteLogadoAsync();

        var habitos = await JsonAsync(await client.GetAsync("/api/habitos"));

        Assert.Equal(Iso(Hoje), habitos.GetProperty("hoje").GetString());
        Assert.Equal(0, habitos.GetProperty("dia").GetProperty("aguaMl").GetInt32());
        Assert.Equal(2000, habitos.GetProperty("metas").GetProperty("aguaMl").GetInt32());
        Assert.Equal(7, habitos.GetProperty("ultimos7Dias").GetArrayLength());
        Assert.Equal(Iso(Hoje), habitos.GetProperty("ultimos7Dias")[6].GetProperty("data").GetString());
    }

    [Fact]
    public async Task Meta_de_agua_vem_do_plano_do_perfil()
    {
        var client = await fabrica.CriarClienteLogadoAsync();
        (await client.PutAsJsonAsync("/api/perfil", new
        {
            dataNascimento = "1995-05-10", sexo = "Masculino", alturaCm = 180, pesoKg = 80,
            nivelAtividade = "Moderado", objetivo = "Manter", diasAcademiaPorSemana = 3,
        })).EnsureSuccessStatusCode();

        var habitos = await JsonAsync(await client.GetAsync("/api/habitos"));

        Assert.Equal(2800, habitos.GetProperty("metas").GetProperty("aguaMl").GetInt32()); // 35 ml × 80 kg
    }

    [Fact]
    public async Task Agua_soma_desfaz_e_nao_fica_negativa()
    {
        var client = await fabrica.CriarClienteLogadoAsync();

        await JsonAsync(await AguaAsync(client, 250));
        var depois = await JsonAsync(await AguaAsync(client, 500));
        Assert.Equal(750, depois.GetProperty("dia").GetProperty("aguaMl").GetInt32());

        var desfeito = await JsonAsync(await AguaAsync(client, -1000));
        Assert.Equal(0, desfeito.GetProperty("dia").GetProperty("aguaMl").GetInt32());
    }

    [Fact]
    public async Task Bater_a_meta_conta_na_sequencia()
    {
        var client = await fabrica.CriarClienteLogadoAsync();

        await JsonAsync(await AguaAsync(client, 2000, Hoje.AddDays(-2)));
        await JsonAsync(await AguaAsync(client, 2000, Hoje.AddDays(-1)));
        var antes = await JsonAsync(await client.GetAsync("/api/habitos"));
        Assert.Equal(2, antes.GetProperty("sequenciaAgua").GetInt32());

        var depois = await JsonAsync(await AguaAsync(client, 2000));
        Assert.Equal(3, depois.GetProperty("sequenciaAgua").GetInt32());
    }

    [Fact]
    public async Task Sono_e_passos_do_dia()
    {
        var client = await fabrica.CriarClienteLogadoAsync();

        var salvo = await JsonAsync(await client.PutAsJsonAsync($"/api/habitos/{Iso(Hoje)}", new { sonoHoras = 7.25m, passos = 9500 }));
        Assert.Equal(7.3m, salvo.GetProperty("dia").GetProperty("sonoHoras").GetDecimal());
        Assert.Equal(9500, salvo.GetProperty("dia").GetProperty("passos").GetInt32());

        var limpo = await JsonAsync(await client.PutAsJsonAsync($"/api/habitos/{Iso(Hoje)}", new { sonoHoras = (decimal?)null, passos = (int?)null }));
        Assert.Equal(JsonValueKind.Null, limpo.GetProperty("dia").GetProperty("sonoHoras").ValueKind);
    }

    [Fact]
    public async Task Dias_fora_da_janela_e_valores_invalidos_sao_recusados()
    {
        var client = await fabrica.CriarClienteLogadoAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await AguaAsync(client, 250, Hoje.AddDays(1))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AguaAsync(client, 250, Hoje.AddDays(-61))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AguaAsync(client, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync($"/api/habitos/{Iso(Hoje)}", new { sonoHoras = 30, passos = 10 })).StatusCode);
    }

    [Fact]
    public async Task Cada_pessoa_ve_so_os_proprios_habitos()
    {
        var ana = await fabrica.CriarClienteLogadoAsync();
        var bia = await fabrica.CriarClienteLogadoAsync();

        await JsonAsync(await AguaAsync(ana, 750));
        var daBia = await JsonAsync(await bia.GetAsync("/api/habitos"));

        Assert.Equal(0, daBia.GetProperty("dia").GetProperty("aguaMl").GetInt32());
    }
}
