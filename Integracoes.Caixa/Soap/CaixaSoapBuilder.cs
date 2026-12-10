using System.Globalization;
using System.Xml.Linq;
using Integracoes.Caixa.Modelos;

namespace Integracoes.Caixa.Soap;

// Monta os envelopes SOAP 1.1 (document/literal) na ordem exigida pelos XSD oficiais da CEF.
// Só a raiz SERVICO_ENTRADA e o HEADER são qualificados; os demais elementos ficam sem namespace.
internal sealed class CaixaSoapBuilder(CaixaCobrancaOptions options)
{
    internal static readonly XNamespace Soap = "http://schemas.xmlsoap.org/soap/envelope/";
    internal static readonly XNamespace Sibar = "http://caixa.gov.br/sibar";
    internal static readonly XNamespace Manutencao = "http://caixa.gov.br/sibar/manutencao_cobranca_bancaria/boleto/externo";
    internal static readonly XNamespace Consulta = "http://caixa.gov.br/sibar/consulta_cobranca_bancaria/boleto";

    internal const string OperacaoInclui = "INCLUI_BOLETO";
    internal const string OperacaoBaixa = "BAIXA_BOLETO";
    internal const string OperacaoConsulta = "CONSULTA_BOLETO";

    private const int TamanhoNome = 40;
    private const int TamanhoLogradouro = 40;
    private const int TamanhoBairro = 15;
    private const int TamanhoCidade = 15;
    private const int TamanhoNumeroDocumento = 11;
    private const short CodigoMoedaReal = 9;

    public XDocument Incluir(CaixaBeneficiario beneficiario, CaixaRegistroBoleto boleto, DateTime agora)
    {
        ArgumentNullException.ThrowIfNull(beneficiario);
        ArgumentNullException.ThrowIfNull(boleto);
        ValidarBoleto(boleto);

        var autenticacao = CaixaAutenticacao.Calcular(
            beneficiario.CodigoBeneficiario,
            boleto.NossoNumero,
            beneficiario.CpfCnpj,
            boleto.DataVencimento,
            boleto.Valor);

        var titulo = new XElement("TITULO",
            new XElement("NOSSO_NUMERO", boleto.NossoNumero.ToString(CultureInfo.InvariantCulture)),
            options.BoletoHibrido ? new XElement("TIPO", "HIBRIDO") : null,
            new XElement("NUMERO_DOCUMENTO", boleto.NumeroDocumento.Trim()),
            new XElement("DATA_VENCIMENTO", CaixaTexto.Data(boleto.DataVencimento)),
            new XElement("VALOR", CaixaTexto.Decimal2(boleto.Valor)),
            new XElement("TIPO_ESPECIE", options.TipoEspecie.ToString("00", CultureInfo.InvariantCulture)),
            new XElement("FLAG_ACEITE", "N"),
            new XElement("DATA_EMISSAO", CaixaTexto.Data(boleto.DataEmissao)),
            JurosMora(boleto),
            new XElement("POS_VENCIMENTO",
                new XElement("ACAO", "DEVOLVER"),
                new XElement("NUMERO_DIAS", boleto.DiasDevolucao.ToString(CultureInfo.InvariantCulture))),
            new XElement("CODIGO_MOEDA", CodigoMoedaReal.ToString(CultureInfo.InvariantCulture)),
            Pagador(boleto.Pagador));

        var dados = new XElement("DADOS",
            new XElement(OperacaoInclui,
                CodigoBeneficiario(beneficiario),
                titulo));

        return Envelope(Manutencao, Header(options.VersaoManutencao, autenticacao, OperacaoInclui, beneficiario, agora), dados);
    }

    // Na CEF, BAIXA_BOLETO = cancelar o boleto no banco (não é registro de pagamento).
    public XDocument Baixar(CaixaBeneficiario beneficiario, long nossoNumero, DateTime agora)
    {
        ArgumentNullException.ThrowIfNull(beneficiario);

        var autenticacao = CaixaAutenticacao.Calcular(beneficiario.CodigoBeneficiario, nossoNumero, beneficiario.CpfCnpj);

        var dados = new XElement("DADOS",
            new XElement(OperacaoBaixa,
                CodigoBeneficiario(beneficiario),
                new XElement("NOSSO_NUMERO", nossoNumero.ToString(CultureInfo.InvariantCulture))));

        return Envelope(Manutencao, Header(options.VersaoManutencao, autenticacao, OperacaoBaixa, beneficiario, agora), dados);
    }

    public XDocument Consultar(CaixaBeneficiario beneficiario, long nossoNumero, DateTime agora)
    {
        ArgumentNullException.ThrowIfNull(beneficiario);

        var autenticacao = CaixaAutenticacao.Calcular(beneficiario.CodigoBeneficiario, nossoNumero, beneficiario.CpfCnpj);

        var dados = new XElement("DADOS",
            new XElement(OperacaoConsulta,
                CodigoBeneficiario(beneficiario),
                new XElement("NOSSO_NUMERO", nossoNumero.ToString(CultureInfo.InvariantCulture))));

        return Envelope(Consulta, Header(options.VersaoConsulta, autenticacao, OperacaoConsulta, beneficiario, agora), dados);
    }

    private XElement Header(string versao, string autenticacao, string operacao, CaixaBeneficiario beneficiario, DateTime agora)
    {
        var agencia = CaixaTexto.SomenteDigitos(beneficiario.Agencia);

        return new XElement(Sibar + "HEADER",
            new XElement("VERSAO", versao),
            new XElement("AUTENTICACAO", autenticacao),
            new XElement("USUARIO_SERVICO", options.UsuarioServico),
            new XElement("OPERACAO", operacao),
            new XElement("SISTEMA_ORIGEM", options.SistemaOrigem),
            agencia.Length > 0 ? new XElement("UNIDADE", agencia.PadLeft(4, '0')[^4..]) : null,
            new XElement("DATA_HORA", agora.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)));
    }

    private static XDocument Envelope(XNamespace servico, XElement header, XElement dados) =>
        new(
            new XDeclaration("1.0", "utf-8", null),
            new XElement(Soap + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soapenv", Soap),
                new XAttribute(XNamespace.Xmlns + "ext", servico),
                new XAttribute(XNamespace.Xmlns + "sib", Sibar),
                new XElement(Soap + "Header"),
                new XElement(Soap + "Body",
                    new XElement(servico + "SERVICO_ENTRADA", header, dados))));

    private static XElement CodigoBeneficiario(CaixaBeneficiario beneficiario) =>
        new("CODIGO_BENEFICIARIO", beneficiario.CodigoBeneficiario.ToString("D7", CultureInfo.InvariantCulture));

    // Juros por valor fixo ao dia, a partir do dia seguinte ao vencimento; sem juros = ISENTO.
    private static XElement JurosMora(CaixaRegistroBoleto boleto) =>
        boleto.JurosPorDia is > 0
            ? new XElement("JUROS_MORA",
                new XElement("TIPO", "VALOR_POR_DIA"),
                new XElement("DATA", CaixaTexto.Data(boleto.DataVencimento.AddDays(1))),
                new XElement("VALOR", CaixaTexto.Decimal2(boleto.JurosPorDia.Value)))
            : new XElement("JUROS_MORA",
                new XElement("TIPO", "ISENTO"),
                new XElement("VALOR", "0.00"));

    private static XElement Pagador(CaixaPagador pagador)
    {
        var documento = CaixaTexto.SomenteDigitos(pagador.CpfCnpj);
        var nome = CaixaTexto.Normalizar(pagador.Nome, TamanhoNome);

        if (string.IsNullOrEmpty(nome))
            throw new ArgumentException("Nome do pagador é obrigatório.", nameof(pagador));

        var identificacao = documento.Length switch
        {
            11 => new object[] { new XElement("CPF", documento), new XElement("NOME", nome) },
            14 => new object[] { new XElement("CNPJ", documento), new XElement("RAZAO_SOCIAL", nome) },
            _ => throw new ArgumentException("CPF/CNPJ do pagador inválido.", nameof(pagador))
        };

        return new XElement("PAGADOR", identificacao, Endereco(pagador.Endereco));
    }

    private static XElement? Endereco(CaixaEndereco? endereco)
    {
        if (endereco is null)
            return null;

        var cep = CaixaTexto.SomenteDigitos(endereco.Cep);
        var uf = CaixaTexto.Normalizar(endereco.Uf, 2);

        if (cep.Length != 8 || uf.Length != 2)
            return null;

        return new XElement("ENDERECO",
            new XElement("LOGRADOURO", CaixaTexto.Normalizar(endereco.Logradouro, TamanhoLogradouro)),
            new XElement("BAIRRO", CaixaTexto.Normalizar(endereco.Bairro, TamanhoBairro)),
            new XElement("CIDADE", CaixaTexto.Normalizar(endereco.Cidade, TamanhoCidade)),
            new XElement("UF", uf),
            new XElement("CEP", cep));
    }

    private static void ValidarBoleto(CaixaRegistroBoleto boleto)
    {
        if (!CaixaNossoNumero.IsValido(boleto.NossoNumero))
            throw new ArgumentException("Nosso número deve ter 17 dígitos e iniciar com 14.", nameof(boleto));

        if (string.IsNullOrWhiteSpace(boleto.NumeroDocumento) || boleto.NumeroDocumento.Trim().Length > TamanhoNumeroDocumento)
            throw new ArgumentException("Número do documento deve ter de 1 a 11 caracteres.", nameof(boleto));

        if (boleto.Valor <= 0)
            throw new ArgumentException("Valor do boleto deve ser maior que zero.", nameof(boleto));

        if (boleto.DataVencimento.Date < boleto.DataEmissao.Date)
            throw new ArgumentException("Vencimento não pode ser anterior à emissão.", nameof(boleto));

        if (boleto.DiasDevolucao is < 0 or > 999)
            throw new ArgumentException("Dias para devolução devem estar entre 0 e 999.", nameof(boleto));
    }
}
