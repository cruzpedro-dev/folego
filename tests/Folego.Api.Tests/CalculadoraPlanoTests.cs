using Folego.Api.Perfis;

namespace Folego.Api.Tests;

/// <summary>Contas do plano (sem banco). Valores esperados conferidos à mão.</summary>
public class CalculadoraPlanoTests
{
    private static DadosCalculo Homem30Anos(Objetivo objetivo = Objetivo.Emagrecer) =>
        new(Idade: 30, Sexo.Masculino, AlturaCm: 180, PesoKg: 80, NivelAtividade.Moderado, objetivo);

    [Fact]
    public void Homem_emagrecendo_tem_deficit_limitado_a_500_kcal()
    {
        // TMB = 10·80 + 6,25·180 − 5·30 + 5 = 1780; gasto = 1780 · 1,55 = 2759.
        // Déficit de 20% seria 552 → limitado a 500 → 2259 → 2260.
        var r = CalculadoraPlano.Calcular(Homem30Anos());

        Assert.Null(r.Bloqueio);
        Assert.NotNull(r.Plano);
        Assert.Equal(1780, r.Plano.TmbKcal);
        Assert.Equal(2760, r.Plano.GastoDiarioKcal);
        Assert.Equal(2260, r.Plano.MetaKcal);
        Assert.Empty(r.Plano.Avisos);
    }

    [Fact]
    public void Macros_do_homem_emagrecendo()
    {
        // Proteína 2,0 g/kg = 160 g; gordura 25% de 2260 / 9 = 62,8 → 63 g;
        // carboidrato (2260 − 640 − 567) / 4 = 263 g; água 35 ml · 80 = 2800 ml.
        var plano = CalculadoraPlano.Calcular(Homem30Anos()).Plano!;

        Assert.Equal(new Macros(ProteinaG: 160, CarboidratoG: 263, GorduraG: 63), plano.Macros);
        Assert.Equal(2800, plano.AguaMl);
    }

    [Fact]
    public void Ganhar_massa_tem_superavit_limitado_a_300_kcal()
    {
        // 2759 + min(275,9; 300) = 3034,9 → 3030.
        var r = CalculadoraPlano.Calcular(Homem30Anos(Objetivo.GanharMassa));

        Assert.Equal(3030, r.Plano!.MetaKcal);
        Assert.Equal(144, r.Plano.Macros.ProteinaG); // 1,8 g/kg
    }

    [Fact]
    public void Manter_usa_o_proprio_gasto()
    {
        var r = CalculadoraPlano.Calcular(Homem30Anos(Objetivo.Manter));

        Assert.Equal(r.Plano!.GastoDiarioKcal, r.Plano.MetaKcal);
    }

    [Fact]
    public void Meta_nunca_fica_abaixo_do_gasto_em_repouso()
    {
        // Mulher 25 anos, 165 cm, 60 kg, sedentária: TMB = 600 + 1031,25 − 125 − 161 = 1345,25.
        // Gasto 1614 − 20% = 1291, abaixo da TMB → ajustada para 1345 → 1350, com aviso.
        var r = CalculadoraPlano.Calcular(new(25, Sexo.Feminino, 165, 60, NivelAtividade.Sedentario, Objetivo.Emagrecer));

        Assert.Equal(1350, r.Plano!.MetaKcal);
        Assert.Equal(r.Plano.TmbKcal, r.Plano.MetaKcal);
        Assert.Contains(r.Plano.Avisos, a => a.Contains("mínimo seguro"));
    }

    [Fact]
    public void Meta_nunca_fica_abaixo_de_1200_kcal_para_mulher()
    {
        // Mulher 60 anos, 150 cm, 45 kg, sedentária: TMB = 450 + 937,5 − 300 − 161 = 926,5.
        var r = CalculadoraPlano.Calcular(new(60, Sexo.Feminino, 150, 45, NivelAtividade.Sedentario, Objetivo.Emagrecer));

        Assert.Equal(CalculadoraPlano.MinimoKcalFeminino, r.Plano!.MetaKcal);
    }

    [Fact]
    public void Com_obesidade_proteina_usa_o_peso_de_referencia()
    {
        // 175 cm, 120 kg → IMC 39,2. Peso de referência (IMC 25) = 25 · 1,75² = 76,6 kg → 2,0 g/kg = 153 g.
        var r = CalculadoraPlano.Calcular(new(40, Sexo.Masculino, 175, 120, NivelAtividade.Leve, Objetivo.Emagrecer));

        Assert.Equal(39.2, r.Imc);
        Assert.Equal("Obesidade grau II", r.CategoriaImc);
        Assert.Equal(153, r.Plano!.Macros.ProteinaG);
    }

    [Fact]
    public void Calorias_dos_macros_batem_com_a_meta()
    {
        var plano = CalculadoraPlano.Calcular(Homem30Anos(Objetivo.Saude)).Plano!;
        var kcalDosMacros = plano.Macros.ProteinaG * 4 + plano.Macros.CarboidratoG * 4 + plano.Macros.GorduraG * 9;

        Assert.InRange(kcalDosMacros, plano.MetaKcal - 5, plano.MetaKcal + 5);
    }

    [Theory]
    [InlineData(17, false, false, false, "adultos")]
    [InlineData(30, true, false, false, "gravidez")]
    [InlineData(30, false, true, false, "condição de saúde")]
    [InlineData(30, false, false, true, "transtorno alimentar")]
    public void Situacoes_de_risco_nao_recebem_plano(int idade, bool gestante, bool condicao, bool transtorno, string trecho)
    {
        var dados = new DadosCalculo(idade, Sexo.Feminino, 165, 60, NivelAtividade.Leve, Objetivo.Manter,
            gestante, condicao, transtorno);

        var r = CalculadoraPlano.Calcular(dados);

        Assert.Null(r.Plano);
        Assert.Contains(trecho, r.Bloqueio);
    }

    [Fact]
    public void Abaixo_do_peso_nao_recebe_plano_para_emagrecer_mas_recebe_para_ganhar()
    {
        // 170 cm, 50 kg → IMC 17,3.
        var emagrecer = CalculadoraPlano.Calcular(new(25, Sexo.Feminino, 170, 50, NivelAtividade.Leve, Objetivo.Emagrecer));
        var ganhar = CalculadoraPlano.Calcular(new(25, Sexo.Feminino, 170, 50, NivelAtividade.Leve, Objetivo.GanharMassa));

        Assert.Null(emagrecer.Plano);
        Assert.Equal("Abaixo do peso", emagrecer.CategoriaImc);
        Assert.NotNull(ganhar.Plano);
    }

    [Theory]
    [InlineData(18.4, "Abaixo do peso")]
    [InlineData(18.5, "Peso adequado")]
    [InlineData(24.9, "Peso adequado")]
    [InlineData(25.0, "Sobrepeso")]
    [InlineData(30.0, "Obesidade grau I")]
    [InlineData(35.0, "Obesidade grau II")]
    [InlineData(40.0, "Obesidade grau III")]
    public void Categorias_do_imc(double imc, string categoria)
    {
        Assert.Equal(categoria, CalculadoraPlano.CategoriaImc(imc));
    }

    [Theory]
    [InlineData("2000-06-15", "2026-06-14", 25)]
    [InlineData("2000-06-15", "2026-06-15", 26)]
    [InlineData("2000-02-29", "2026-02-28", 25)]
    [InlineData("2000-02-29", "2026-03-01", 26)]
    public void Idade_conta_o_aniversario(string nascimento, string hoje, int idade)
    {
        Assert.Equal(idade, CalculadoraPlano.CalcularIdade(DateOnly.Parse(nascimento), DateOnly.Parse(hoje)));
    }
}
