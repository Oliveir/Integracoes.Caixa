namespace Integracoes.Caixa.Tests;

public class CaixaAutenticacaoTests
{
    // Exemplo do manual (item 4.3) para manutenção de títulos.
    [Fact]
    public void MontarTexto_Manutencao_SegueExemploDoManual()
    {
        var texto = CaixaAutenticacao.MontarTexto(
            200400, 0, "00.123.456/7891-24", new DateTime(2016, 10, 5), 1500.50m);

        Assert.Equal("0200400000000000000000000510201600000000015005000123456789124", texto);
    }

    // Exemplo do manual para consulta: vencimento e valor zerados.
    [Fact]
    public void MontarTexto_Consulta_ZeraVencimentoEValor()
    {
        var texto = CaixaAutenticacao.MontarTexto(200400, 14000000000012345, "00123456789124");

        Assert.Equal("0200400140000000000123450000000000000000000000000123456789124", texto);
    }

    [Fact]
    public void Calcular_RetornaSha256EmBase64DoTexto()
    {
        var hash = CaixaAutenticacao.Calcular(200400, 14000000000012345, "00123456789124");

        Assert.Equal("Te7Rw2zdxO7Z8Sh2fekjjWOJT837xhQ7oKI0DRVtaLI=", hash);
    }

    [Fact]
    public void MontarTexto_ComCpf_CompletaCom14Posicoes()
    {
        var texto = CaixaAutenticacao.MontarTexto(1, 1, "123.456.789-01");

        Assert.EndsWith("00012345678901", texto);
        Assert.Equal(61, texto.Length);
    }

    [Fact]
    public void MontarTexto_DocumentoInvalido_Falha()
    {
        Assert.Throws<ArgumentException>(() => CaixaAutenticacao.MontarTexto(1, 1, "123"));
    }
}
