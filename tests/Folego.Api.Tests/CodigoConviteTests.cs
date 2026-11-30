using Folego.Api.Auth;

namespace Folego.Api.Tests;

/// <summary>Formato e normalização do código de convite (sem banco).</summary>
public class CodigoConviteTests
{
    [Fact]
    public void Codigo_tem_formato_XXXX_XXXX_XXXX_sem_caracteres_confusos()
    {
        for (var i = 0; i < 100; i++)
        {
            var codigo = ServicoConvites.GerarCodigo();

            Assert.Matches("^[A-HJKMNP-Z2-9]{4}-[A-HJKMNP-Z2-9]{4}-[A-HJKMNP-Z2-9]{4}$", codigo);
        }
    }

    [Fact]
    public void Codigos_gerados_sao_diferentes()
    {
        var codigos = Enumerable.Range(0, 1000).Select(_ => ServicoConvites.GerarCodigo()).ToHashSet();

        Assert.Equal(1000, codigos.Count);
    }

    [Theory]
    [InlineData("ABCD-EFGH-JKMN")]
    [InlineData("abcd-efgh-jkmn")]
    [InlineData("ABCDEFGHJKMN")]
    [InlineData("  abcd efgh jkmn ")]
    public void Hash_ignora_tracos_espacos_e_maiusculas(string digitado)
    {
        Assert.Equal(ServicoConvites.Hash("ABCD-EFGH-JKMN"), ServicoConvites.Hash(digitado));
    }

    [Fact]
    public void Hash_tem_64_caracteres()
    {
        Assert.Equal(64, ServicoConvites.Hash("ABCD-EFGH-JKMN").Length);
    }
}
