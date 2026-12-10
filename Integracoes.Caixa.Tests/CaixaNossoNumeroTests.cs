namespace Integracoes.Caixa.Tests;

public class CaixaNossoNumeroTests
{
    [Fact]
    public void Gerar_PrefixaCom14E17Digitos()
    {
        Assert.Equal(14000000000000001, CaixaNossoNumero.Gerar(1));
        Assert.Equal(14999999999999999, CaixaNossoNumero.Gerar(CaixaNossoNumero.SequencialMaximo));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1_000_000_000_000_000)]
    public void Gerar_SequencialForaDaFaixa_Falha(long sequencial)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CaixaNossoNumero.Gerar(sequencial));
    }

    [Theory]
    [InlineData(14000000000000001, true)]
    [InlineData(14000000000000000, false)]
    [InlineData(0, false)]
    [InlineData(24000000000000001, false)]
    public void IsValido(long nossoNumero, bool esperado)
    {
        Assert.Equal(esperado, CaixaNossoNumero.IsValido(nossoNumero));
    }
}
