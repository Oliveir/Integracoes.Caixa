namespace Integracoes.Caixa.Tests;

public class CaixaTextoTests
{
    [Fact]
    public void Normalizar_RemoveAcentoEConverteParaMaiusculas()
    {
        Assert.Equal("JOAO DA CONCEICAO", CaixaTexto.Normalizar("  João da   Conceição ", 40));
    }

    [Fact]
    public void Normalizar_TrocaCaracterNaoPermitidoPorEspaco()
    {
        Assert.Equal("RUA A N 10 APTO", CaixaTexto.Normalizar("Rua A nº 10 #apto", 40));
    }

    [Fact]
    public void Normalizar_CortaNoTamanhoMaximo()
    {
        Assert.Equal("SAO JOSE DOS CA", CaixaTexto.Normalizar("São José dos Campos", 15));
    }

    [Theory]
    [InlineData(1500.50, 150050)]
    [InlineData(0.105, 11)]
    [InlineData(10, 1000)]
    public void Centavos(decimal valor, long esperado)
    {
        Assert.Equal(esperado, CaixaTexto.Centavos(valor));
    }
}
