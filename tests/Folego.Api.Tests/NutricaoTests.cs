using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Folego.Api.Nutricao;

namespace Folego.Api.Tests;

/// <summary>TACO (busca), diário de refeições e refeições favoritas.</summary>
public class NutricaoTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private static readonly TimeZoneInfo FusoBrasil = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    private static DateOnly Hoje => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, FusoBrasil).DateTime);

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage resposta)
    {
        var texto = await resposta.Content.ReadAsStringAsync();
        Assert.True(resposta.IsSuccessStatusCode, $"{(int)resposta.StatusCode}: {texto}");
        return JsonDocument.Parse(texto).RootElement;
    }

    private static int IdDe(string nome) => CatalogoAlimentos.Todos.Single(a => a.Nome == nome).Id;

    private static Task<HttpResponseMessage> RegistrarAsync(HttpClient c, string refeicao, int alimentoId, decimal gramas, DateOnly? data = null) =>
        c.PostAsJsonAsync("/api/diario", new { data = data?.ToString("yyyy-MM-dd"), refeicao, alimentoId, gramas });

    private static JsonElement Refeicao(JsonElement diario, string nome) =>
        diario.GetProperty("refeicoes").EnumerateArray().First(r => r.GetProperty("refeicao").GetString() == nome);

    // --- Catálogo (sem banco) ---

    [Fact]
    public void Catalogo_tem_a_TACO_sem_os_alimentos_incompletos()
    {
        // 597 na TACO; 5 sem energia ou macros (não analisados: 2 leites, iogurte de abacaxi, coco verde e aguardente).
        Assert.Equal(592, CatalogoAlimentos.Todos.Count);
        Assert.All(CatalogoAlimentos.Todos, a => Assert.True(a.Completo));
        Assert.DoesNotContain(CatalogoAlimentos.Todos, a => a.Nome == "Leite, de vaca, integral");
    }

    [Fact]
    public void Valores_conferem_com_a_tabela()
    {
        var arroz = CatalogoAlimentos.Buscar(1)!;

        Assert.Equal("Arroz, integral, cozido", arroz.Nome);
        Assert.Equal("Cereais e derivados", arroz.Grupo);
        Assert.Equal(123.53, arroz.Kcal);
        Assert.Equal(2.59, arroz.ProteinaG);
    }

    [Fact]
    public void Busca_ignora_acento_e_maiusculas_e_exige_todas_as_palavras()
    {
        var resultado = CatalogoAlimentos.Pesquisar("FEIJAO carioca cozido");

        Assert.NotEmpty(resultado);
        Assert.All(resultado, a =>
        {
            var nome = CatalogoAlimentos.Normalizar(a.Nome);
            Assert.Contains("feijao", nome);
            Assert.Contains("carioca", nome);
            Assert.Contains("cozido", nome);
        });
    }

    [Fact]
    public void Busca_mostra_primeiro_quem_comeca_com_a_palavra()
    {
        var resultado = CatalogoAlimentos.Pesquisar("arroz");

        Assert.StartsWith("Arroz", resultado[0].Nome);
    }

    [Fact]
    public void Busca_casa_o_comeco_das_palavras()
    {
        // "ovo" acha "Ovo, de galinha…" mas não "Pão, de forma… (contém 'ovo' no meio de outra palavra)".
        Assert.All(CatalogoAlimentos.Pesquisar("ovo"), a =>
            Assert.Contains(CatalogoAlimentos.Normalizar(a.Nome).Split(' '), p => p.StartsWith("ovo")));
        Assert.Empty(CatalogoAlimentos.Pesquisar("   "));
    }

    [Fact]
    public void Nutrientes_sao_proporcionais_aos_gramas()
    {
        var arroz = CatalogoAlimentos.Buscar(1)!;

        var porcao = Nutrientes.De(arroz, 150).Arredondado();

        Assert.Equal(185, porcao.Kcal); // 123,53 × 1,5 = 185,3
        Assert.Equal(3.9, porcao.ProteinaG); // 2,59 × 1,5 = 3,885
    }

    // --- API ---

    [Fact]
    public async Task Busca_pela_API()
    {
        var c = await fabrica.CriarClienteLogadoAsync();

        var resultado = await JsonAsync(await c.GetAsync("/api/alimentos?busca=banana%20prata&limite=5"));

        Assert.InRange(resultado.GetArrayLength(), 1, 5);
        Assert.Contains("Banana", resultado[0].GetProperty("nome").GetString());
    }

    [Fact]
    public async Task Diario_soma_por_refeicao_e_no_dia_e_mostra_as_metas_do_plano()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        (await c.PutAsJsonAsync("/api/perfil", new
        {
            dataNascimento = "1995-05-10", sexo = "Masculino", alturaCm = 180, pesoKg = 80,
            nivelAtividade = "Moderado", objetivo = "Emagrecer", diasAcademiaPorSemana = 3,
        })).EnsureSuccessStatusCode();

        await JsonAsync(await RegistrarAsync(c, "Almoco", 1, 150));
        var diario = await JsonAsync(await RegistrarAsync(c, "Almoco", 1, 50));

        var almoco = Refeicao(diario, "Almoco");
        Assert.Equal(2, almoco.GetProperty("itens").GetArrayLength());
        Assert.Equal(247, almoco.GetProperty("totais").GetProperty("kcal").GetDouble()); // 123,53 × 2
        Assert.Equal(247, diario.GetProperty("totais").GetProperty("kcal").GetDouble());
        Assert.Equal(0, Refeicao(diario, "Jantar").GetProperty("itens").GetArrayLength());
        Assert.Equal(5, diario.GetProperty("refeicoes").GetArrayLength());
        Assert.True(diario.GetProperty("metas").GetProperty("kcal").GetInt32() > 1500);
        Assert.Contains("TACO", diario.GetProperty("fonte").GetString());
    }

    [Fact]
    public async Task Editar_e_apagar_item_do_diario()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        var diario = await JsonAsync(await RegistrarAsync(c, "Lanche", 1, 100));
        var id = Refeicao(diario, "Lanche").GetProperty("itens")[0].GetProperty("id").GetInt32();

        var editado = await JsonAsync(await c.PutAsJsonAsync($"/api/diario/{id}", new { refeicao = "Jantar", gramas = 200 }));
        Assert.Equal(0, Refeicao(editado, "Lanche").GetProperty("itens").GetArrayLength());
        Assert.Equal(200m, Refeicao(editado, "Jantar").GetProperty("itens")[0].GetProperty("gramas").GetDecimal());

        var apagado = await JsonAsync(await c.DeleteAsync($"/api/diario/{id}"));
        Assert.Equal(0, apagado.GetProperty("totais").GetProperty("kcal").GetDouble());
    }

    [Fact]
    public async Task Sem_perfil_o_diario_funciona_sem_metas()
    {
        var c = await fabrica.CriarClienteLogadoAsync();

        var diario = await JsonAsync(await c.GetAsync("/api/diario"));

        Assert.Equal(JsonValueKind.Null, diario.GetProperty("metas").ValueKind);
        Assert.Equal(Hoje.ToString("yyyy-MM-dd"), diario.GetProperty("data").GetString());
    }

    [Fact]
    public async Task Item_invalido_e_recusado()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        var incompleto = 458; // Leite, de vaca, integral: sem energia na TACO

        Assert.Equal(HttpStatusCode.BadRequest, (await RegistrarAsync(c, "Almoco", 99999, 100)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await RegistrarAsync(c, "Almoco", incompleto, 100)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await RegistrarAsync(c, "Almoco", 1, 0)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await RegistrarAsync(c, "Almoco", 1, 100, Hoje.AddDays(1))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/diario", new { refeicao = "Brunch", alimentoId = 1, gramas = 100 })).StatusCode);
    }

    [Fact]
    public async Task Favorita_criada_do_diario_registra_tudo_de_novo_com_um_toque()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        var ontem = Hoje.AddDays(-1);
        var arroz = IdDe("Arroz, tipo 1, cozido");
        var feijao = IdDe("Feijão, carioca, cozido");
        await JsonAsync(await RegistrarAsync(c, "Almoco", arroz, 150, ontem));
        await JsonAsync(await RegistrarAsync(c, "Almoco", feijao, 100, ontem));

        var favorita = await JsonAsync(await c.PostAsJsonAsync("/api/favoritas/do-diario",
            new { nome = "Almoço de sempre", data = ontem.ToString("yyyy-MM-dd"), refeicao = "Almoco" }));
        Assert.Equal(2, favorita.GetProperty("itens").GetArrayLength());
        var id = favorita.GetProperty("id").GetInt32();

        var hoje = await JsonAsync(await c.PostAsJsonAsync($"/api/favoritas/{id}/registrar", new { refeicao = "Jantar" }));
        var jantar = Refeicao(hoje, "Jantar").GetProperty("itens");
        Assert.Equal(2, jantar.GetArrayLength());
        Assert.Equal(arroz, jantar[0].GetProperty("alimento").GetProperty("id").GetInt32());
        Assert.Equal(favorita.GetProperty("totais").GetProperty("kcal").GetDouble(), hoje.GetProperty("totais").GetProperty("kcal").GetDouble());

        var lista = await JsonAsync(await c.GetAsync("/api/favoritas"));
        Assert.Equal("Almoço de sempre", lista[0].GetProperty("nome").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/favoritas/{id}")).StatusCode);
        Assert.Equal(0, (await JsonAsync(await c.GetAsync("/api/favoritas"))).GetArrayLength());
    }

    [Fact]
    public async Task Favorita_precisa_de_nome_e_itens()
    {
        var c = await fabrica.CriarClienteLogadoAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/favoritas", new { nome = "", itens = new[] { new { alimentoId = 1, gramas = 100 } } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/favoritas", new { nome = "Vazia", itens = Array.Empty<object>() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/favoritas/do-diario",
            new { nome = "Nada", data = Hoje.ToString("yyyy-MM-dd"), refeicao = "Ceia" })).StatusCode);
    }

    [Fact]
    public async Task Cada_pessoa_ve_so_o_proprio_diario_e_favoritas()
    {
        var ana = await fabrica.CriarClienteLogadoAsync();
        var bia = await fabrica.CriarClienteLogadoAsync();
        var diario = await JsonAsync(await RegistrarAsync(ana, "Almoco", 1, 100));
        var itemId = Refeicao(diario, "Almoco").GetProperty("itens")[0].GetProperty("id").GetInt32();
        var favorita = await JsonAsync(await ana.PostAsJsonAsync("/api/favoritas",
            new { nome = "Da Ana", itens = new[] { new { alimentoId = 1, gramas = 100 } } }));
        var favId = favorita.GetProperty("id").GetInt32();

        Assert.Equal(0, (await JsonAsync(await bia.GetAsync("/api/diario"))).GetProperty("totais").GetProperty("kcal").GetDouble());
        Assert.Equal(HttpStatusCode.NotFound, (await bia.DeleteAsync($"/api/diario/{itemId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bia.PostAsJsonAsync($"/api/favoritas/{favId}/registrar", new { refeicao = "Almoco" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bia.DeleteAsync($"/api/favoritas/{favId}")).StatusCode);
    }
}
