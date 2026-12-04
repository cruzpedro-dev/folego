using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Folego.Api.Engajamento;

namespace Folego.Api.Tests;

/// <summary>Pontos, níveis, sequências, conquistas e modo casal.</summary>
public class GamificacaoTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    // --- Regras ---

    [Theory]
    [InlineData(0, 1, "Iniciante")]
    [InlineData(99, 1, "Iniciante")]
    [InlineData(100, 2, "Iniciante")]
    [InlineData(400, 3, "Constante")]
    [InlineData(3600, 7, "Dedicado")]
    [InlineData(10_000, 11, "Lenda")]
    public void Niveis(int pontos, int nivel, string titulo)
    {
        var n = Gamificacao.CalcularNivel(pontos);

        Assert.Equal(nivel, n.Numero);
        Assert.Equal(titulo, n.Titulo);
        Assert.InRange(pontos, n.PontosNivelAtual, n.PontosProximoNivel - 1);
    }

    [Fact]
    public void Maior_sequencia_de_dias()
    {
        var d = new DateOnly(2026, 11, 1);
        DateOnly[] dias = [d, d.AddDays(1), d.AddDays(2), d.AddDays(5), d.AddDays(6), d.AddDays(2)];

        Assert.Equal(3, Gamificacao.MaiorSequencia(dias));
        Assert.Equal(0, Gamificacao.MaiorSequencia([]));
    }

    [Fact]
    public void Sequencia_de_semanas_com_a_semana_atual_ainda_aberta()
    {
        var atual = new DateOnly(2026, 11, 30); // segunda
        var porSemana = new Dictionary<DateOnly, int>
        {
            [atual.AddDays(-35)] = 3, [atual.AddDays(-28)] = 3, [atual.AddDays(-21)] = 3, [atual.AddDays(-14)] = 1,
            [atual.AddDays(-7)] = 4, [atual] = 1,
        };

        var (seqAtual, maior) = Gamificacao.SequenciaSemanas(porSemana, 3, atual);

        Assert.Equal(1, seqAtual); // só a semana passada (a atual ainda não bateu)
        Assert.Equal(3, maior);
    }

    [Fact]
    public void Sequencia_de_checkins_aceita_ate_8_dias_entre_eles()
    {
        var hoje = new DateOnly(2026, 12, 1);
        DateOnly[] datas = [hoje.AddDays(-30), hoje.AddDays(-15), hoje.AddDays(-8), hoje];

        Assert.Equal(3, Gamificacao.SequenciaCheckins(datas, hoje)); // hoje, −8 e −15 (até 8 dias entre eles); −30 quebra
        Assert.Equal(0, Gamificacao.SequenciaCheckins([hoje.AddDays(-20)], hoje));
    }

    [Fact]
    public void Codigos_de_conquista_sao_unicos()
    {
        Assert.Equal(Gamificacao.Conquistas.Count, Gamificacao.Conquistas.Select(c => c.Codigo).Distinct().Count());
    }

    // --- API ---

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage r)
    {
        var texto = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {texto}");
        return JsonDocument.Parse(texto).RootElement;
    }

    private static object Perfil(decimal? pesoMeta = null) => new
    {
        dataNascimento = "1995-05-10", sexo = "Masculino", alturaCm = 180, pesoKg = 80, pesoMetaKg = pesoMeta,
        nivelAtividade = "Moderado", objetivo = "Emagrecer", diasAcademiaPorSemana = 3,
    };

    private static async Task TreinarAsync(HttpClient c, decimal carga)
    {
        var plano = await JsonAsync(await c.GetAsync("/api/treino"));
        var fichaId = plano.GetProperty("fichas")[0].GetProperty("id").GetInt32();
        var id = (await JsonAsync(await c.PostAsJsonAsync("/api/treino/sessoes", new { fichaId }))).GetProperty("id").GetInt32();
        (await c.PostAsJsonAsync($"/api/treino/sessoes/{id}/series", new { exercicioSlug = "supino-reto-barra", cargaKg = carga, repeticoes = 10 })).EnsureSuccessStatusCode();
        (await c.PostAsync($"/api/treino/sessoes/{id}/finalizar", null)).EnsureSuccessStatusCode();
    }

    private static JsonElement Conquista(JsonElement progresso, string codigo) =>
        progresso.GetProperty("conquistas").EnumerateArray().Single(c => c.GetProperty("codigo").GetString() == codigo);

    [Fact]
    public async Task Conquistas_e_pontos_pela_API()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        (await c.PutAsJsonAsync("/api/perfil", Perfil(pesoMeta: 78))).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync("/api/treino/gerar", new { })).EnsureSuccessStatusCode();

        var vazio = await JsonAsync(await c.GetAsync("/api/progresso"));
        Assert.Equal(0, vazio.GetProperty("pontos").GetInt32());
        Assert.False(Conquista(vazio, "primeiro-treino").GetProperty("conquistada").GetBoolean());

        await TreinarAsync(c, 40);
        await TreinarAsync(c, 42.5m); // recorde
        (await c.PostAsJsonAsync("/api/checkins", new { pesoKg = 80 })).EnsureSuccessStatusCode();

        var depois = await JsonAsync(await c.GetAsync("/api/progresso"));
        var primeiroTreino = Conquista(depois, "primeiro-treino");
        Assert.True(primeiroTreino.GetProperty("conquistada").GetBoolean());
        Assert.True(primeiroTreino.GetProperty("nova").GetBoolean());
        Assert.True(Conquista(depois, "primeiro-recorde").GetProperty("conquistada").GetBoolean());
        Assert.True(Conquista(depois, "primeiro-checkin").GetProperty("conquistada").GetBoolean());
        Assert.Equal(2, Conquista(depois, "treinos-10").GetProperty("atual").GetInt32());
        // 2 treinos (100) + 1 check-in (30) + 3 conquistas (300).
        Assert.Equal(430, depois.GetProperty("pontos").GetInt32());
        Assert.Equal(3, depois.GetProperty("nivel").GetProperty("numero").GetInt32());
        Assert.Equal(0, depois.GetProperty("metaPeso").GetProperty("percentual").GetInt32());

        // Na segunda consulta a conquista já não é "nova".
        var deNovo = await JsonAsync(await c.GetAsync("/api/progresso"));
        Assert.False(Conquista(deNovo, "primeiro-treino").GetProperty("nova").GetBoolean());
    }

    [Fact]
    public async Task Dupla_por_convite_e_desafios()
    {
        var ana = await fabrica.CriarClienteLogadoAsync();
        var bia = await fabrica.CriarClienteLogadoAsync();

        var convite = await JsonAsync(await ana.PostAsync("/api/casal/convite", null));
        var codigo = convite.GetProperty("conviteCodigo").GetString()!;
        Assert.Equal(6, codigo.Length);

        // Não dá para aceitar o próprio convite, nem código errado.
        Assert.Equal(HttpStatusCode.BadRequest, (await ana.PostAsJsonAsync("/api/casal/aceitar", new { codigo })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await bia.PostAsJsonAsync("/api/casal/aceitar", new { codigo = "ZZZZZZ" })).StatusCode);

        var dupla = await JsonAsync(await bia.PostAsJsonAsync("/api/casal/aceitar", new { codigo = codigo.ToLowerInvariant() }));
        Assert.Equal("Pessoa Teste", dupla.GetProperty("parceiro").GetString());
        Assert.Contains("só seus", dupla.GetProperty("privacidade").GetString());

        // Ana não pode convidar outra pessoa enquanto estiver na dupla.
        Assert.Equal(HttpStatusCode.Conflict, (await ana.PostAsync("/api/casal/convite", null)).StatusCode);

        // Desafio de água (competição) e de passos (cooperação, meta somada).
        await JsonAsync(await ana.PostAsJsonAsync("/api/casal/desafios", new { tipo = "Agua", modo = "Competicao" }));
        var comPassos = await JsonAsync(await bia.PostAsJsonAsync("/api/casal/desafios", new { tipo = "Passos", modo = "Cooperacao", alvo = 10000, dias = 7 }));
        Assert.Equal(2, comPassos.GetProperty("desafios").GetArrayLength());
        Assert.Equal(HttpStatusCode.BadRequest,
            (await ana.PostAsJsonAsync("/api/casal/desafios", new { tipo = "Passos", modo = "Cooperacao" })).StatusCode);

        var hoje = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")).DateTime);
        (await ana.PutAsJsonAsync($"/api/habitos/{hoje:yyyy-MM-dd}", new { passos = 6000 })).EnsureSuccessStatusCode();
        (await bia.PutAsJsonAsync($"/api/habitos/{hoje:yyyy-MM-dd}", new { passos = 5000 })).EnsureSuccessStatusCode();
        (await bia.PostAsJsonAsync("/api/habitos/agua", new { ml = 3000 })).EnsureSuccessStatusCode();

        var placar = await JsonAsync(await ana.GetAsync("/api/casal"));
        var passos = placar.GetProperty("desafios").EnumerateArray().Single(d => d.GetProperty("tipo").GetString() == "Passos");
        Assert.Equal(6000, passos.GetProperty("eu").GetInt32());
        Assert.Equal(5000, passos.GetProperty("parceiro").GetInt32());
        Assert.Equal("Meta batida juntos!", passos.GetProperty("resultado").GetString());
        var agua = placar.GetProperty("desafios").EnumerateArray().Single(d => d.GetProperty("tipo").GetString() == "Agua");
        Assert.Equal(0, agua.GetProperty("eu").GetInt32());
        Assert.Equal(1, agua.GetProperty("parceiro").GetInt32());

        // A conquista "Em dupla" aparece para as duas.
        Assert.True(Conquista(await JsonAsync(await bia.GetAsync("/api/progresso")), "dupla").GetProperty("conquistada").GetBoolean());

        // Desfazer a dupla apaga os desafios.
        Assert.Equal(HttpStatusCode.NoContent, (await bia.DeleteAsync("/api/casal")).StatusCode);
        var sozinha = await JsonAsync(await ana.GetAsync("/api/casal"));
        Assert.Equal(JsonValueKind.Null, sozinha.GetProperty("parceiro").ValueKind);
        Assert.Equal(0, sozinha.GetProperty("desafios").GetArrayLength());
    }

    [Fact]
    public async Task Sem_dupla_nao_cria_desafio()
    {
        var c = await fabrica.CriarClienteLogadoAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await c.PostAsJsonAsync("/api/casal/desafios", new { tipo = "Agua", modo = "Competicao" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.DeleteAsync("/api/casal")).StatusCode);
    }
}
