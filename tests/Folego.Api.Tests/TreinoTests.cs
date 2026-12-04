using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Folego.Api.Tests;

/// <summary>Montar o treino, fazer sessões, registrar séries e receber a sugestão de carga, pela API.</summary>
public class TreinoTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private static async Task<JsonElement> JsonAsync(HttpResponseMessage resposta)
    {
        var texto = await resposta.Content.ReadAsStringAsync();
        Assert.True(resposta.IsSuccessStatusCode, $"{(int)resposta.StatusCode}: {texto}");
        return JsonDocument.Parse(texto).RootElement;
    }

    private static object Perfil(int dias, string objetivo = "Manter") => new
    {
        dataNascimento = "1995-05-10",
        sexo = "Masculino",
        alturaCm = 178,
        pesoKg = 78,
        nivelAtividade = "Moderado",
        objetivo,
        diasAcademiaPorSemana = dias,
    };

    private async Task<HttpClient> ClienteComPerfilAsync(int dias = 3, string objetivo = "Manter")
    {
        var client = await fabrica.CriarClienteLogadoAsync();
        (await client.PutAsJsonAsync("/api/perfil", Perfil(dias, objetivo))).EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<JsonElement> GerarAsync(HttpClient client, int? dias = null) =>
        await JsonAsync(await client.PostAsJsonAsync("/api/treino/gerar", new { diasPorSemana = dias }));

    private static int FichaId(JsonElement plano, string letra) =>
        plano.GetProperty("fichas").EnumerateArray().First(f => f.GetProperty("letra").GetString() == letra).GetProperty("id").GetInt32();

    private static async Task<JsonElement> IniciarAsync(HttpClient client, int fichaId) =>
        await JsonAsync(await client.PostAsJsonAsync("/api/treino/sessoes", new { fichaId }));

    private static Task<HttpResponseMessage> SerieAsync(HttpClient client, int sessaoId, string slug, decimal carga, int reps) =>
        client.PostAsJsonAsync($"/api/treino/sessoes/{sessaoId}/series", new { exercicioSlug = slug, cargaKg = carga, repeticoes = reps });

    private static JsonElement Exercicio(JsonElement sessao, string slug) =>
        sessao.GetProperty("exercicios").EnumerateArray().First(e => e.GetProperty("exercicio").GetProperty("slug").GetString() == slug);

    // --- Exercícios ---

    [Fact]
    public async Task Lista_exercicios_e_filtra_por_musculo()
    {
        var client = await fabrica.CriarClienteLogadoAsync();

        var todos = await JsonAsync(await client.GetAsync("/api/exercicios"));
        var peito = await JsonAsync(await client.GetAsync("/api/exercicios?musculo=Peitoral"));

        Assert.True(todos.GetArrayLength() >= 50);
        Assert.All(peito.EnumerateArray(), e => Assert.Equal("Peitoral", e.GetProperty("musculo").GetString()));
    }

    [Fact]
    public async Task Detalhe_do_exercicio_tem_execucao_em_portugues()
    {
        var client = await fabrica.CriarClienteLogadoAsync();

        var supino = await JsonAsync(await client.GetAsync("/api/exercicios/supino-reto-barra"));

        Assert.Equal("Supino reto com barra", supino.GetProperty("nome").GetString());
        Assert.Equal(3, supino.GetProperty("execucao").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/exercicios/nao-existe")).StatusCode);
    }

    // --- Montar o treino ---

    [Fact]
    public async Task Sem_perfil_nao_monta_treino()
    {
        var client = await fabrica.CriarClienteLogadoAsync();

        var resposta = await client.PostAsJsonAsync("/api/treino/gerar", new { });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/treino")).StatusCode);
    }

    [Fact]
    public async Task Monta_pelos_dias_do_perfil_ou_pelos_dias_escolhidos()
    {
        var client = await ClienteComPerfilAsync(dias: 4);

        var pelosDoPerfil = await GerarAsync(client);
        Assert.Equal(4, pelosDoPerfil.GetProperty("fichas").GetArrayLength());
        Assert.Equal(FichaId(pelosDoPerfil, "A"), pelosDoPerfil.GetProperty("proximaFichaId").GetInt32());
        Assert.Equal(0, pelosDoPerfil.GetProperty("semana").GetProperty("treinosFeitos").GetInt32());

        var escolhido = await GerarAsync(client, dias: 2);
        Assert.Equal(2, escolhido.GetProperty("fichas").GetArrayLength());
        Assert.Equal("Corpo inteiro AB", escolhido.GetProperty("nome").GetString());
    }

    [Fact]
    public async Task Perfil_sem_dias_de_academia_precisa_escolher()
    {
        var client = await ClienteComPerfilAsync(dias: 0);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/treino/gerar", new { })).StatusCode);
        Assert.Equal(3, (await GerarAsync(client, dias: 3)).GetProperty("fichas").GetArrayLength());
    }

    [Fact]
    public async Task Trocar_exercicio_da_ficha()
    {
        var client = await ClienteComPerfilAsync();
        var plano = await GerarAsync(client);
        var fichaA = plano.GetProperty("fichas")[0];
        var item = fichaA.GetProperty("itens")[0];
        var itemId = item.GetProperty("id").GetInt32();
        var outroSlug = fichaA.GetProperty("itens")[1].GetProperty("exercicio").GetProperty("slug").GetString();

        var trocar = await client.PutAsJsonAsync($"/api/treino/itens/{itemId}",
            new { exercicioSlug = "supino-maquina", series = 4, repsMin = 10, repsMax = 12, descansoSeg = 90 });
        var trocado = await JsonAsync(trocar);
        Assert.Equal("supino-maquina", trocado.GetProperty("exercicio").GetProperty("slug").GetString());
        Assert.Equal(4, trocado.GetProperty("series").GetInt32());

        var inexistente = await client.PutAsJsonAsync($"/api/treino/itens/{itemId}",
            new { exercicioSlug = "voar", series = 3, repsMin = 8, repsMax = 12, descansoSeg = 90 });
        Assert.Equal(HttpStatusCode.BadRequest, inexistente.StatusCode);

        var repetido = await client.PutAsJsonAsync($"/api/treino/itens/{itemId}",
            new { exercicioSlug = outroSlug, series = 3, repsMin = 8, repsMax = 12, descansoSeg = 90 });
        Assert.Equal(HttpStatusCode.BadRequest, repetido.StatusCode);

        var faixaInvertida = await client.PutAsJsonAsync($"/api/treino/itens/{itemId}",
            new { exercicioSlug = "supino-maquina", series = 3, repsMin = 12, repsMax = 8, descansoSeg = 90 });
        Assert.Equal(HttpStatusCode.BadRequest, faixaInvertida.StatusCode);
    }

    // --- Sessões ---

    [Fact]
    public async Task Treino_completo_sugere_subir_a_carga_na_proxima_vez()
    {
        var client = await ClienteComPerfilAsync(dias: 3);
        var plano = await GerarAsync(client);
        var fichaA = FichaId(plano, "A");

        // 1º treino A: primeira vez, sem sugestão de carga.
        var sessao1 = await IniciarAsync(client, fichaA);
        var supino1 = Exercicio(sessao1, "supino-reto-barra");
        Assert.Equal("PrimeiraVez", supino1.GetProperty("sugestao").GetProperty("tipo").GetString());
        var id1 = sessao1.GetProperty("id").GetInt32();
        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.Created, (await SerieAsync(client, id1, "supino-reto-barra", 40, 12)).StatusCode);
        await JsonAsync(await client.PostAsync($"/api/treino/sessoes/{id1}/finalizar", null));

        // A próxima ficha passa a ser a B, e a semana conta 1 treino.
        var depois = await JsonAsync(await client.GetAsync("/api/treino"));
        Assert.Equal(FichaId(plano, "B"), depois.GetProperty("proximaFichaId").GetInt32());
        Assert.Equal(1, depois.GetProperty("semana").GetProperty("treinosFeitos").GetInt32());

        // 2º treino A: fez 12 nas 3 séries → sobe para 42,5 kg.
        var sessao2 = await IniciarAsync(client, fichaA);
        var supino2 = Exercicio(sessao2, "supino-reto-barra");
        Assert.Equal("Subir", supino2.GetProperty("sugestao").GetProperty("tipo").GetString());
        Assert.Equal(42.5m, supino2.GetProperty("sugestao").GetProperty("cargaKg").GetDecimal());
        Assert.Equal(3, supino2.GetProperty("ultimaVez").GetArrayLength());
    }

    [Fact]
    public async Task So_um_treino_em_andamento_por_vez()
    {
        var client = await ClienteComPerfilAsync();
        var plano = await GerarAsync(client);

        var primeira = await IniciarAsync(client, FichaId(plano, "A"));
        var deNovo = await IniciarAsync(client, FichaId(plano, "A"));
        var outra = await client.PostAsJsonAsync("/api/treino/sessoes", new { fichaId = FichaId(plano, "B") });

        Assert.Equal(primeira.GetProperty("id").GetInt32(), deNovo.GetProperty("id").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, outra.StatusCode);
        Assert.Equal(primeira.GetProperty("id").GetInt32(),
            (await JsonAsync(await client.GetAsync("/api/treino"))).GetProperty("sessaoEmAndamentoId").GetInt32());

        // Com treino aberto, também não dá para montar outro treino.
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/treino/gerar", new { })).StatusCode);
    }

    [Fact]
    public async Task Nao_termina_sem_series_e_nao_registra_depois_de_terminar()
    {
        var client = await ClienteComPerfilAsync();
        var plano = await GerarAsync(client);
        var id = (await IniciarAsync(client, FichaId(plano, "A"))).GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/api/treino/sessoes/{id}/finalizar", null)).StatusCode);

        (await SerieAsync(client, id, "supino-reto-barra", 40, 10)).EnsureSuccessStatusCode();
        await JsonAsync(await client.PostAsync($"/api/treino/sessoes/{id}/finalizar", null));

        Assert.Equal(HttpStatusCode.Conflict, (await SerieAsync(client, id, "supino-reto-barra", 40, 10)).StatusCode);
    }

    [Fact]
    public async Task Serie_invalida_e_recusada()
    {
        var client = await ClienteComPerfilAsync();
        var plano = await GerarAsync(client);
        var id = (await IniciarAsync(client, FichaId(plano, "A"))).GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.BadRequest, (await SerieAsync(client, id, "supino-reto-barra", -5, 10)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SerieAsync(client, id, "supino-reto-barra", 40, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SerieAsync(client, id, "nao-existe", 40, 10)).StatusCode);
    }

    [Fact]
    public async Task Peso_corporal_ignora_a_carga_e_exercicio_fora_da_ficha_entra_na_sessao()
    {
        var client = await ClienteComPerfilAsync();
        var plano = await GerarAsync(client);
        var id = (await IniciarAsync(client, FichaId(plano, "A"))).GetProperty("id").GetInt32();

        var flexao = await JsonAsync(await SerieAsync(client, id, "flexao-de-bracos", 20, 15));
        Assert.Equal(0m, flexao.GetProperty("cargaKg").GetDecimal());

        var sessao = await JsonAsync(await client.GetAsync($"/api/treino/sessoes/{id}"));
        var extra = Exercicio(sessao, "flexao-de-bracos");
        Assert.Equal(JsonValueKind.Null, extra.GetProperty("itemId").ValueKind);
        Assert.Equal(1, extra.GetProperty("feitas").GetArrayLength());
    }

    [Fact]
    public async Task Apagar_serie_renumera_as_seguintes()
    {
        var client = await ClienteComPerfilAsync();
        var plano = await GerarAsync(client);
        var id = (await IniciarAsync(client, FichaId(plano, "A"))).GetProperty("id").GetInt32();
        var s1 = await JsonAsync(await SerieAsync(client, id, "supino-reto-barra", 40, 12));
        await JsonAsync(await SerieAsync(client, id, "supino-reto-barra", 40, 11));
        await JsonAsync(await SerieAsync(client, id, "supino-reto-barra", 40, 10));

        var apagar = await client.DeleteAsync($"/api/treino/sessoes/{id}/series/{s1.GetProperty("id").GetInt32()}");
        Assert.Equal(HttpStatusCode.NoContent, apagar.StatusCode);

        var feitas = Exercicio(await JsonAsync(await client.GetAsync($"/api/treino/sessoes/{id}")), "supino-reto-barra")
            .GetProperty("feitas").EnumerateArray().ToList();
        Assert.Equal([1, 2], feitas.Select(f => f.GetProperty("ordem").GetInt32()));
        Assert.Equal([11, 10], feitas.Select(f => f.GetProperty("repeticoes").GetInt32()));
    }

    [Fact]
    public async Task Descartar_treino_em_andamento()
    {
        var client = await ClienteComPerfilAsync();
        var plano = await GerarAsync(client);
        var id = (await IniciarAsync(client, FichaId(plano, "A"))).GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/treino/sessoes/{id}")).StatusCode);

        var depois = await JsonAsync(await client.GetAsync("/api/treino"));
        Assert.Equal(JsonValueKind.Null, depois.GetProperty("sessaoEmAndamentoId").ValueKind);
    }

    [Fact]
    public async Task Montar_treino_novo_mantem_o_historico()
    {
        var client = await ClienteComPerfilAsync();
        var plano = await GerarAsync(client);
        var id = (await IniciarAsync(client, FichaId(plano, "A"))).GetProperty("id").GetInt32();
        (await SerieAsync(client, id, "agachamento-livre", 60, 10)).EnsureSuccessStatusCode();
        await JsonAsync(await client.PostAsync($"/api/treino/sessoes/{id}/finalizar", null));

        await GerarAsync(client, dias: 4);

        var historico = await JsonAsync(await client.GetAsync("/api/treino/sessoes"));
        Assert.Equal(1, historico.GetArrayLength());
        Assert.Equal(600m, historico[0].GetProperty("volumeKg").GetDecimal());
        var antiga = await JsonAsync(await client.GetAsync($"/api/treino/sessoes/{id}"));
        Assert.Equal(JsonValueKind.Null, antiga.GetProperty("fichaId").ValueKind);
        Assert.Equal("A", antiga.GetProperty("letra").GetString());

        var progresso = await JsonAsync(await client.GetAsync("/api/exercicios/agachamento-livre/progresso"));
        Assert.Equal(60m, progresso[0].GetProperty("cargaMaxKg").GetDecimal());
    }

    [Fact]
    public async Task Cada_pessoa_ve_so_os_proprios_treinos()
    {
        var ana = await ClienteComPerfilAsync();
        var bia = await ClienteComPerfilAsync();
        var plano = await GerarAsync(ana);
        var fichaA = FichaId(plano, "A");
        var id = (await IniciarAsync(ana, fichaA)).GetProperty("id").GetInt32();
        var itemId = plano.GetProperty("fichas")[0].GetProperty("itens")[0].GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.NotFound, (await bia.GetAsync($"/api/treino/sessoes/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SerieAsync(bia, id, "supino-reto-barra", 40, 10)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bia.PostAsJsonAsync("/api/treino/sessoes", new { fichaId = fichaA })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bia.PutAsJsonAsync($"/api/treino/itens/{itemId}",
            new { exercicioSlug = "supino-maquina", series = 3, repsMin = 8, repsMax = 12, descansoSeg = 90 })).StatusCode);
    }
}
