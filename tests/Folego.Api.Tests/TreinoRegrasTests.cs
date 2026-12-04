using Folego.Api.Perfis;
using Folego.Api.Treinos;

namespace Folego.Api.Tests;

/// <summary>Catálogo de exercícios, gerador de divisão e progressão de carga (sem banco).</summary>
public class TreinoRegrasTests
{
    // --- Catálogo ---

    [Fact]
    public void Slugs_sao_unicos_e_em_minusculas_com_traco()
    {
        var slugs = CatalogoExercicios.Todos.Select(e => e.Slug).ToList();

        Assert.Equal(slugs.Count, slugs.Distinct().Count());
        Assert.All(slugs, s => Assert.Matches("^[a-z0-9]+(-[a-z0-9]+)*$", s));
    }

    [Fact]
    public void Todo_exercicio_tem_execucao_e_dica()
    {
        Assert.All(CatalogoExercicios.Todos, e =>
        {
            Assert.InRange(e.Execucao.Count, 3, 5);
            Assert.False(string.IsNullOrWhiteSpace(e.Dica));
            Assert.DoesNotContain(e.MusculoPrincipal, e.MusculosSecundarios);
        });
    }

    [Fact]
    public void Todo_musculo_tem_pelo_menos_um_exercicio()
    {
        foreach (var musculo in Enum.GetValues<Musculo>())
            Assert.Contains(CatalogoExercicios.Todos, e => e.MusculoPrincipal == musculo);
    }

    [Fact]
    public void Alternativas_sao_do_mesmo_musculo_e_nao_incluem_o_proprio()
    {
        var alternativas = CatalogoExercicios.Alternativas("supino-reto-barra").ToList();

        Assert.NotEmpty(alternativas);
        Assert.All(alternativas, e => Assert.Equal(Musculo.Peitoral, e.MusculoPrincipal));
        Assert.DoesNotContain(alternativas, e => e.Slug == "supino-reto-barra");
    }

    // --- Gerador ---

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    [InlineData(4, 4)]
    [InlineData(5, 5)]
    [InlineData(6, 3)]
    [InlineData(7, 3)]
    public void Numero_de_fichas_pelos_dias(int dias, int fichas)
    {
        var treino = GeradorTreino.Gerar(dias, Objetivo.Manter);

        Assert.Equal(fichas, treino.Fichas.Count);
        Assert.Equal(Enumerable.Range(0, fichas).Select(i => ((char)('A' + i)).ToString()), treino.Fichas.Select(f => f.Letra));
    }

    [Fact]
    public void Todas_as_fichas_usam_exercicios_do_catalogo_sem_repetir_na_mesma_ficha()
    {
        for (var dias = 1; dias <= 7; dias++)
        {
            foreach (var ficha in GeradorTreino.Gerar(dias, Objetivo.Manter).Fichas)
            {
                Assert.InRange(ficha.Itens.Count, 5, 8);
                Assert.All(ficha.Itens, i => Assert.NotNull(CatalogoExercicios.Buscar(i.ExercicioSlug)));
                Assert.Equal(ficha.Itens.Count, ficha.Itens.Select(i => i.ExercicioSlug).Distinct().Count());
            }
        }
    }

    [Fact]
    public void Semana_cobre_os_grandes_grupos_musculares()
    {
        Musculo[] grandes = [Musculo.Peitoral, Musculo.Costas, Musculo.Ombros, Musculo.Quadriceps, Musculo.Posteriores];

        for (var dias = 1; dias <= 7; dias++)
        {
            var trabalhados = GeradorTreino.Gerar(dias, Objetivo.Manter).Fichas
                .SelectMany(f => f.Itens)
                .Select(i => CatalogoExercicios.Obter(i.ExercicioSlug).MusculoPrincipal)
                .ToHashSet();

            Assert.All(grandes, m => Assert.Contains(m, trabalhados));
        }
    }

    [Fact]
    public void Ganhar_massa_tem_mais_series_e_menos_repeticoes_nos_compostos()
    {
        var supino = CatalogoExercicios.Obter("supino-reto-barra");

        var massa = GeradorTreino.Prescrever(supino, Objetivo.GanharMassa);
        var saude = GeradorTreino.Prescrever(supino, Objetivo.Saude);

        Assert.Equal(new ItemGerado("supino-reto-barra", 4, 6, 10, 120), massa);
        Assert.True(saude.Series < massa.Series);
        Assert.True(saude.RepsMin > massa.RepsMin);
    }

    [Fact]
    public void Prancha_e_contada_em_segundos()
    {
        var prancha = GeradorTreino.Prescrever(CatalogoExercicios.Obter("prancha"), Objetivo.GanharMassa);

        Assert.Equal(new ItemGerado("prancha", 3, 30, 45, 45), prancha);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public void Dias_fora_da_faixa_dao_erro(int dias)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GeradorTreino.Gerar(dias, Objetivo.Manter));
    }

    // --- Progressão ---

    private static readonly Exercicio Supino = CatalogoExercicios.Obter("supino-reto-barra");
    private static readonly Exercicio Agachamento = CatalogoExercicios.Obter("agachamento-livre");
    private static readonly Exercicio Rosca = CatalogoExercicios.Obter("rosca-alternada-halteres");

    private static SerieFeita[] Series(params (decimal carga, int reps)[] series) =>
        series.Select(s => new SerieFeita(s.carga, s.reps)).ToArray();

    [Fact]
    public void Sem_historico_nao_sugere_carga()
    {
        var s = ProgressaoCarga.Sugerir(Supino, 3, 8, 12, []);

        Assert.Equal(TipoSugestao.PrimeiraVez, s.Tipo);
        Assert.Null(s.CargaKg);
    }

    [Fact]
    public void Todas_as_series_no_maximo_sobe_a_carga()
    {
        var s = ProgressaoCarga.Sugerir(Supino, 3, 8, 12, Series((40, 12), (40, 12), (40, 12)));

        Assert.Equal(TipoSugestao.Subir, s.Tipo);
        Assert.Equal(42.5m, s.CargaKg);
        Assert.Contains("42,5 kg", s.Mensagem);
    }

    [Fact]
    public void Composto_de_perna_sobe_5_kg_e_halter_sobe_2_kg()
    {
        Assert.Equal(65m, ProgressaoCarga.Sugerir(Agachamento, 3, 8, 12, Series((60, 12), (60, 12), (60, 12))).CargaKg);
        Assert.Equal(14m, ProgressaoCarga.Sugerir(Rosca, 3, 10, 12, Series((12, 12), (12, 12), (12, 12))).CargaKg);
    }

    [Fact]
    public void Faltou_uma_serie_no_maximo_mantem_a_carga()
    {
        var s = ProgressaoCarga.Sugerir(Supino, 3, 8, 12, Series((40, 12), (40, 11), (40, 9)));

        Assert.Equal(TipoSugestao.Manter, s.Tipo);
        Assert.Equal(40m, s.CargaKg);
    }

    [Fact]
    public void Fez_menos_series_que_o_previsto_mantem_a_carga()
    {
        var s = ProgressaoCarga.Sugerir(Supino, 3, 8, 12, Series((40, 12), (40, 12)));

        Assert.Equal(TipoSugestao.Manter, s.Tipo);
    }

    [Fact]
    public void Nenhuma_serie_no_minimo_baixa_a_carga()
    {
        var s = ProgressaoCarga.Sugerir(Supino, 3, 8, 12, Series((50, 6), (50, 5), (50, 4)));

        Assert.Equal(TipoSugestao.Baixar, s.Tipo);
        Assert.Equal(47.5m, s.CargaKg);
    }

    [Fact]
    public void Carga_de_trabalho_e_a_maior_com_o_minimo_de_repeticoes()
    {
        // Aquecimento com 20 kg e uma tentativa com 50 kg que não chegou no mínimo: a carga de trabalho é 40.
        var s = ProgressaoCarga.Sugerir(Supino, 3, 8, 12, Series((20, 12), (40, 10), (40, 9), (50, 5)));

        Assert.Equal(40m, s.CargaKg);
    }

    [Fact]
    public void Peso_corporal_sugere_mais_repeticoes_sem_carga()
    {
        var flexao = CatalogoExercicios.Obter("flexao-de-bracos");

        var subir = ProgressaoCarga.Sugerir(flexao, 3, 8, 12, Series((0, 12), (0, 12), (0, 12)));
        var manter = ProgressaoCarga.Sugerir(flexao, 3, 8, 12, Series((0, 12), (0, 8), (0, 7)));

        Assert.Equal(TipoSugestao.Subir, subir.Tipo);
        Assert.Null(subir.CargaKg);
        Assert.Equal(TipoSugestao.Manter, manter.Tipo);
    }

    [Fact]
    public void Prancha_sugere_mais_segundos()
    {
        var prancha = CatalogoExercicios.Obter("prancha");

        var s = ProgressaoCarga.Sugerir(prancha, 3, 30, 45, Series((0, 45), (0, 45), (0, 45)));

        Assert.Contains("5 s a mais", s.Mensagem);
    }
}
