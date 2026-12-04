using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Folego.Api.Nutricao;

namespace Folego.Api.Tests;

/// <summary>Banco de receitas fit, filtros por restrição e registro no diário.</summary>
public class ReceitasTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    [Fact]
    public void Todos_os_ingredientes_existem_na_TACO_e_toda_receita_tem_preparo()
    {
        Assert.True(CatalogoReceitas.Todas.Count >= 15);
        Assert.Equal(CatalogoReceitas.Todas.Count, CatalogoReceitas.Todas.Select(r => r.Slug).Distinct().Count());
        Assert.All(CatalogoReceitas.Todas, r =>
        {
            Assert.All(r.Ingredientes.Where(i => i.AlimentoId is not null), i => Assert.NotNull(CatalogoAlimentos.Buscar(i.AlimentoId!.Value)));
            Assert.NotEmpty(r.Preparo);
            Assert.InRange(r.PorPorcao().Kcal, 50, 900);
        });
    }

    [Fact]
    public void Cookie_fit_esta_no_banco()
    {
        var cookie = CatalogoReceitas.Buscar("cookie-fit-banana-aveia");

        Assert.NotNull(cookie);
        Assert.Equal(CategoriaReceita.Doce, cookie.Categoria);
    }

    [Fact]
    public void Nutrientes_por_porcao_dividem_pelo_rendimento()
    {
        var mousse = CatalogoReceitas.Buscar("mousse-de-iogurte-e-morango")!;
        // 170 g iogurte desnatado (41) + 100 g morango (30) + 10 g mel (309) ≈ 69,7 + 30,3 + 30,9.
        Assert.InRange(mousse.PorPorcao().Kcal, 125, 135);

        var cookie = CatalogoReceitas.Buscar("cookie-fit-banana-aveia")!;
        var total = cookie.Alimentos.Zip(cookie.Ingredientes.Where(i => i.AlimentoId is not null))
            .Sum(x => (x.First.Kcal ?? 0) * (double)x.Second.Gramas / 100);
        Assert.Equal(total / 4, cookie.PorPorcao().Kcal, 3);
    }

    [Fact]
    public void Vegano_so_recebe_receitas_sem_nada_animal()
    {
        var vegano = new RestricoesCardapio(false, true, false, false, null);

        var permitidas = CatalogoReceitas.Todas.Where(r => CatalogoReceitas.Permitida(r, vegano)).ToList();

        Assert.NotEmpty(permitidas);
        Assert.Contains(permitidas, r => r.Slug == "tofu-mexido");
        Assert.DoesNotContain(permitidas, r => r.Slug is "omelete-de-legumes" or "frango-com-batata-doce" or "overnight-oats");
    }

    [Fact]
    public void Sem_gluten_tira_as_receitas_com_aveia()
    {
        var semGluten = new RestricoesCardapio(false, false, false, true, null);

        Assert.False(CatalogoReceitas.Permitida(CatalogoReceitas.Buscar("cookie-fit-banana-aveia")!, semGluten));
        Assert.True(CatalogoReceitas.Permitida(CatalogoReceitas.Buscar("crepioca")!, semGluten));
    }

    // --- API ---

    private static object Perfil(string objetivo, bool vegano = false, string? alergias = null) => new
    {
        dataNascimento = "1995-05-10", sexo = "Feminino", alturaCm = 165, pesoKg = 60,
        nivelAtividade = "Leve", objetivo, diasAcademiaPorSemana = 3, vegano, alergias,
    };

    [Fact]
    public async Task Lista_filtra_pelo_perfil_e_ordena_pelo_objetivo()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        (await c.PutAsJsonAsync("/api/perfil", Perfil("GanharMassa", alergias: "atum"))).EnsureSuccessStatusCode();

        var lista = JsonDocument.Parse(await c.GetStringAsync("/api/receitas")).RootElement.EnumerateArray().ToList();
        var todas = JsonDocument.Parse(await c.GetStringAsync("/api/receitas?todas=true")).RootElement.EnumerateArray().ToList();

        Assert.DoesNotContain(lista, r => r.GetProperty("slug").GetString() == "salada-de-atum");
        Assert.Contains(todas, r => r.GetProperty("slug").GetString() == "salada-de-atum" && !r.GetProperty("serveParaVoce").GetBoolean());
        var proteinas = lista.Select(r => r.GetProperty("porPorcao").GetProperty("proteinaG").GetDouble()).ToList();
        Assert.Equal(proteinas.OrderByDescending(p => p), proteinas);
    }

    [Fact]
    public async Task Filtra_por_categoria_e_mostra_detalhe()
    {
        var c = await fabrica.CriarClienteLogadoAsync();

        var doces = JsonDocument.Parse(await c.GetStringAsync("/api/receitas?categoria=Doce")).RootElement;
        Assert.All(doces.EnumerateArray(), r => Assert.Equal("Doce", r.GetProperty("categoria").GetString()));

        var detalhe = JsonDocument.Parse(await c.GetStringAsync("/api/receitas/cookie-fit-banana-aveia")).RootElement;
        Assert.Equal(4, detalhe.GetProperty("porcoes").GetInt32());
        Assert.Contains(detalhe.GetProperty("ingredientes").EnumerateArray(), i => i.GetProperty("alimento").ValueKind == JsonValueKind.Null);
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync("/api/receitas/nao-existe")).StatusCode);
    }

    [Fact]
    public async Task Registrar_porcao_no_diario()
    {
        var c = await fabrica.CriarClienteLogadoAsync();
        var cookie = CatalogoReceitas.Buscar("cookie-fit-banana-aveia")!;

        var resposta = await c.PostAsJsonAsync("/api/receitas/cookie-fit-banana-aveia/registrar", new { refeicao = "Lanche", porcoes = 2 });
        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);

        var diario = JsonDocument.Parse(await c.GetStringAsync("/api/diario")).RootElement;
        var lanche = diario.GetProperty("refeicoes").EnumerateArray().First(r => r.GetProperty("refeicao").GetString() == "Lanche");
        Assert.Equal(4, lanche.GetProperty("itens").GetArrayLength()); // 4 ingredientes da TACO (a canela é só texto)
        Assert.Equal(90m, lanche.GetProperty("itens")[0].GetProperty("gramas").GetDecimal()); // 180 g × 2/4
        Assert.Equal(Math.Round(cookie.PorPorcao().Kcal * 2), lanche.GetProperty("totais").GetProperty("kcal").GetDouble(), 1);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await c.PostAsJsonAsync("/api/receitas/cookie-fit-banana-aveia/registrar", new { refeicao = "Lanche", porcoes = 0 })).StatusCode);
    }
}
