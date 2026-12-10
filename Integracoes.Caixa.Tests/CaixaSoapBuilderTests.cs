using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using Integracoes.Caixa.Modelos;
using Integracoes.Caixa.Soap;

namespace Integracoes.Caixa.Tests;

// O XML gerado é validado contra os XSD oficiais publicados pelo barramento da CEF.
public class CaixaSoapBuilderTests
{
    private static readonly DateTime Agora = new(2026, 12, 8, 10, 30, 15);

    private static readonly CaixaBeneficiario Beneficiario = new(123456, "12.345.678/0001-95", "1679");

    [Fact]
    public void Incluir_Hibrido_GeraXmlValidoPeloXsd()
    {
        var builder = new CaixaSoapBuilder(new CaixaCobrancaOptions());

        var envelope = builder.Incluir(Beneficiario, Boleto(), Agora);

        ValidarManutencao(envelope);
        var titulo = Elemento(envelope, "TITULO");
        Assert.Equal("14000000000000123", Valor(titulo, "NOSSO_NUMERO"));
        Assert.Equal("HIBRIDO", Valor(titulo, "TIPO"));
        Assert.Equal("150.75", Valor(titulo, "VALOR"));
        Assert.Equal("2027-01-10", Valor(titulo, "DATA_VENCIMENTO"));
    }

    [Fact]
    public void Incluir_Convencional_NaoInformaTipo()
    {
        var builder = new CaixaSoapBuilder(new CaixaCobrancaOptions { BoletoHibrido = false, VersaoManutencao = "3.0" });

        var envelope = builder.Incluir(Beneficiario, Boleto(), Agora);

        ValidarManutencao(envelope);
        Assert.Null(Elemento(envelope, "TITULO").Element("TIPO"));
        Assert.Equal("3.0", Valor(Elemento(envelope, "HEADER"), "VERSAO"));
    }

    [Fact]
    public void Incluir_PreencheHeaderComHashDaInclusao()
    {
        var builder = new CaixaSoapBuilder(new CaixaCobrancaOptions());

        var header = Elemento(builder.Incluir(Beneficiario, Boleto(), Agora), "HEADER");

        Assert.Equal("3.2", Valor(header, "VERSAO"));
        Assert.Equal("SGCBS02P", Valor(header, "USUARIO_SERVICO"));
        Assert.Equal("INCLUI_BOLETO", Valor(header, "OPERACAO"));
        Assert.Equal("SIGCB", Valor(header, "SISTEMA_ORIGEM"));
        Assert.Equal("1679", Valor(header, "UNIDADE"));
        Assert.Equal("20261208103015", Valor(header, "DATA_HORA"));
        Assert.Equal(
            CaixaAutenticacao.Calcular(123456, 14000000000000123, "12345678000195", new DateTime(2027, 1, 10), 150.75m),
            Valor(header, "AUTENTICACAO"));
    }

    [Fact]
    public void Incluir_JurosPorDiaEDevolucao()
    {
        var builder = new CaixaSoapBuilder(new CaixaCobrancaOptions());

        var titulo = Elemento(builder.Incluir(Beneficiario, Boleto(), Agora), "TITULO");

        var juros = titulo.Element("JUROS_MORA")!;
        Assert.Equal("VALOR_POR_DIA", Valor(juros, "TIPO"));
        Assert.Equal("2027-01-11", Valor(juros, "DATA"));
        Assert.Equal("0.10", Valor(juros, "VALOR"));

        var posVencimento = titulo.Element("POS_VENCIMENTO")!;
        Assert.Equal("DEVOLVER", Valor(posVencimento, "ACAO"));
        Assert.Equal("60", Valor(posVencimento, "NUMERO_DIAS"));
    }

    [Fact]
    public void Incluir_SemJuros_EnviaIsento()
    {
        var builder = new CaixaSoapBuilder(new CaixaCobrancaOptions());

        var envelope = builder.Incluir(Beneficiario, Boleto() with { JurosPorDia = null }, Agora);

        ValidarManutencao(envelope);
        Assert.Equal("ISENTO", Valor(Elemento(envelope, "JUROS_MORA"), "TIPO"));
    }

    [Fact]
    public void Incluir_PagadorPessoaJuridicaSemEndereco_GeraXmlValido()
    {
        var builder = new CaixaSoapBuilder(new CaixaCobrancaOptions());
        var boleto = Boleto() with { Pagador = new CaixaPagador("11.222.333/0001-81", "Construtora Ação Ltda") };

        var envelope = builder.Incluir(Beneficiario, boleto, Agora);

        ValidarManutencao(envelope);
        var pagador = Elemento(envelope, "PAGADOR");
        Assert.Equal("11222333000181", Valor(pagador, "CNPJ"));
        Assert.Equal("CONSTRUTORA ACAO LTDA", Valor(pagador, "RAZAO_SOCIAL"));
        Assert.Null(pagador.Element("ENDERECO"));
    }

    [Fact]
    public void Incluir_NossoNumeroForaDoPadrao_Falha()
    {
        var builder = new CaixaSoapBuilder(new CaixaCobrancaOptions());

        Assert.Throws<ArgumentException>(() => builder.Incluir(Beneficiario, Boleto() with { NossoNumero = 123 }, Agora));
    }

    [Fact]
    public void Incluir_NumeroDocumentoMaiorQue11_Falha()
    {
        var builder = new CaixaSoapBuilder(new CaixaCobrancaOptions());

        Assert.Throws<ArgumentException>(() =>
            builder.Incluir(Beneficiario, Boleto() with { NumeroDocumento = "123456789012" }, Agora));
    }

    [Fact]
    public void Baixar_GeraXmlValidoComHashZerado()
    {
        var builder = new CaixaSoapBuilder(new CaixaCobrancaOptions());

        var envelope = builder.Baixar(Beneficiario, 14000000000000123, Agora);

        ValidarManutencao(envelope);
        Assert.Equal("BAIXA_BOLETO", Valor(Elemento(envelope, "HEADER"), "OPERACAO"));
        Assert.Equal(
            CaixaAutenticacao.Calcular(123456, 14000000000000123, "12345678000195"),
            Valor(Elemento(envelope, "HEADER"), "AUTENTICACAO"));
    }

    [Fact]
    public void Consultar_GeraXmlValidoPeloXsd()
    {
        var builder = new CaixaSoapBuilder(new CaixaCobrancaOptions());

        var envelope = builder.Consultar(Beneficiario, 14000000000000123, Agora);

        Validar(envelope, CaixaSoapBuilder.Consulta, "consulta-sibar.xsd", "consulta-boleto.xsd");
        Assert.Equal("CONSULTA_BOLETO", Valor(Elemento(envelope, "HEADER"), "OPERACAO"));
        Assert.Equal("5.4", Valor(Elemento(envelope, "HEADER"), "VERSAO"));
        Assert.Equal("0123456", Valor(Elemento(envelope, "CONSULTA_BOLETO"), "CODIGO_BENEFICIARIO"));
    }

    // Garante que a validação por XSD realmente pega XML fora do padrão.
    [Fact]
    public void ValidacaoXsd_DetectaCampoObrigatorioAusente()
    {
        var builder = new CaixaSoapBuilder(new CaixaCobrancaOptions());
        var envelope = builder.Incluir(Beneficiario, Boleto(), Agora);
        Elemento(envelope, "CODIGO_MOEDA").Remove();

        var erros = ErrosXsd(envelope, CaixaSoapBuilder.Manutencao, "manutencao-sibar.xsd", "manutencao-boleto.xsd");

        Assert.NotEmpty(erros);
    }

    private static CaixaRegistroBoleto Boleto() =>
        new(
            CaixaNossoNumero.Gerar(123),
            "CR000000045",
            new DateTime(2026, 12, 8),
            new DateTime(2027, 1, 10),
            150.75m,
            new CaixaPagador(
                "123.456.789-09",
                "José da Silva Conceição",
                new CaixaEndereco("Rua das Flores, 100 - Apto 12", "Jardim América", "São José dos Campos", "sp", "12.245-000")),
            0.10m,
            60);

    private static void ValidarManutencao(XDocument envelope) =>
        Validar(envelope, CaixaSoapBuilder.Manutencao, "manutencao-sibar.xsd", "manutencao-boleto.xsd");

    // Valida só o SERVICO_ENTRADA (o envelope SOAP não está nos XSD da CEF).
    private static void Validar(XDocument envelope, XNamespace servico, params string[] xsds)
    {
        var erros = ErrosXsd(envelope, servico, xsds);

        Assert.True(erros.Count == 0, string.Join(Environment.NewLine, erros));
    }

    private static List<string> ErrosXsd(XDocument envelope, XNamespace servico, params string[] xsds)
    {
        var schemas = new XmlSchemaSet { XmlResolver = null };

        foreach (var xsd in xsds)
        {
            using var reader = XmlReader.Create(Path.Combine(AppContext.BaseDirectory, "Xsd", xsd));
            schemas.Add(null, reader);
        }

        schemas.Compile();

        var entrada = envelope.Descendants(servico + "SERVICO_ENTRADA").Single();
        var documento = new XDocument(new XElement(entrada));
        var erros = new List<string>();

        documento.Validate(schemas, (_, e) => erros.Add(e.Message));

        return erros;
    }

    private static XElement Elemento(XDocument documento, string nome) =>
        documento.Descendants().First(x => x.Name.LocalName == nome);

    private static string? Valor(XElement pai, string nome) => pai.Element(nome)?.Value;
}
