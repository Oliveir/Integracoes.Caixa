using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Integracoes.Caixa.Modelos;

namespace Integracoes.Caixa.Soap;

// Lê as respostas da CEF.
// - SOAP Fault ou COD_RETORNO do barramento diferente de "00": falha técnica (CaixaComunicacaoException),
//   a operação pode ser repetida.
// - CONTROLE_NEGOCIAL/COD_RETORNO diferente de "0": recusa de negócio (Sucesso = false + mensagem da CEF).
internal static partial class CaixaSoapParser
{
    private static readonly string[] FormatosDataHora =
    [
        "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd-HH.mm.ss", "dd/MM/yyyy HH:mm:ss",
        "dd.MM.yyyy HH.mm.ss", "yyyyMMddHHmmss", "yyyy-MM-dd", "dd/MM/yyyy"
    ];

    public static CaixaRegistroBoletoResultado LerInclusao(string xml)
    {
        var (dados, retorno) = LerServicoSaida(xml);
        var inclusao = Filho(dados, CaixaSoapBuilder.OperacaoInclui);

        return new CaixaRegistroBoletoResultado(
            retorno.Sucesso,
            retorno.CodigoRetorno,
            retorno.Mensagem,
            Texto(inclusao, "CODIGO_BARRAS"),
            Texto(inclusao, "LINHA_DIGITAVEL"),
            Long(inclusao, "NOSSO_NUMERO"),
            Texto(inclusao, "URL"),
            Texto(inclusao, "QRCODE"),
            Texto(inclusao, "URL_QRCODE"));
    }

    public static CaixaRetorno LerBaixa(string xml) => LerServicoSaida(xml).Retorno;

    public static CaixaConsultaBoletoResultado LerConsulta(string xml)
    {
        var (dados, retorno) = LerServicoSaida(xml);
        var titulo = Filho(Filho(dados, CaixaSoapBuilder.OperacaoConsulta), "TITULO");

        var situacaoTexto = Texto(titulo, "SITUACAO") ?? SituacaoDasMensagens(dados);
        var dataHoraTexto = Texto(titulo, "DATA_HORA_PAGAMENTO");

        return new CaixaConsultaBoletoResultado(
            retorno.Sucesso,
            retorno.CodigoRetorno,
            retorno.Mensagem,
            MapearSituacao(situacaoTexto),
            situacaoTexto,
            Decimal(titulo, "VALOR_PAGO"),
            DataHora(dataHoraTexto),
            dataHoraTexto,
            Texto(titulo, "URL"),
            Texto(titulo, "LINHA_DIGITAVEL"));
    }

    internal static CaixaSituacaoBoleto MapearSituacao(string? texto)
    {
        var normalizado = string.Join(' ', (texto ?? string.Empty).Trim().ToUpperInvariant()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));

        return normalizado switch
        {
            "EM ABERTO" => CaixaSituacaoBoleto.EmAberto,
            "LIQUIDADO" or "LIQUIDADO NO CARTORIO" or "TITULO JA PAGO NO DIA" => CaixaSituacaoBoleto.Liquidado,
            "BAIXA POR DEVOLUCAO" => CaixaSituacaoBoleto.BaixadoPorDevolucao,
            "BAIXA POR PROTESTO" => CaixaSituacaoBoleto.BaixadoPorProtesto,
            "BAIXA POR ESTORNO" => CaixaSituacaoBoleto.BaixadoPorEstorno,
            "ENVIADO AO CARTORIO" or "SOMENTE PARA PROTESTO" or "SUSTADO CARTORIO" => CaixaSituacaoBoleto.EmCartorio,
            _ => CaixaSituacaoBoleto.Desconhecida
        };
    }

    private static (XElement? Dados, CaixaRetorno Retorno) LerServicoSaida(string xml)
    {
        var documento = Carregar(xml);
        var body = documento.Root?.Elements().FirstOrDefault(x => x.Name.LocalName == "Body")
                   ?? throw new CaixaComunicacaoException("Resposta da CEF sem SOAP Body.");

        var fault = body.Elements().FirstOrDefault(x => x.Name.LocalName == "Fault");

        if (fault is not null)
        {
            var mensagem = fault.Elements().FirstOrDefault(x => x.Name.LocalName == "faultstring")?.Value;
            throw new CaixaComunicacaoException($"CEF devolveu SOAP Fault: {mensagem}".Trim());
        }

        var saida = body.Elements().FirstOrDefault(x => x.Name.LocalName == "SERVICO_SAIDA")
                    ?? throw new CaixaComunicacaoException("Resposta da CEF sem SERVICO_SAIDA.");

        var codigoBarramento = Texto(saida, "COD_RETORNO");

        if (!IsZero(codigoBarramento))
        {
            throw new CaixaComunicacaoException(
                $"Barramento da CEF recusou a chamada (COD_RETORNO {codigoBarramento}): {Texto(saida, "MSG_RETORNO")}".Trim());
        }

        var dados = Filho(saida, "DADOS");
        var excecao = Texto(dados, "EXCECAO");
        var controles = dados?.Elements().Where(x => x.Name.LocalName == "CONTROLE_NEGOCIAL").ToArray() ?? [];
        var falha = controles.FirstOrDefault(x => !IsZero(Texto(x, "COD_RETORNO")));
        var mensagens = string.Join(" ", controles.SelectMany(Retornos));

        if (falha is not null)
            return (dados, new CaixaRetorno(false, Texto(falha, "COD_RETORNO"), Vazio(mensagens) ?? Texto(falha, "MSG_RETORNO")));

        if (excecao is not null)
            return (dados, new CaixaRetorno(false, null, excecao));

        return (dados, new CaixaRetorno(true, "0", Vazio(mensagens)));
    }

    private static XDocument Carregar(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
            throw new CaixaComunicacaoException("Resposta vazia da CEF.");

        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };

        try
        {
            using var stringReader = new StringReader(xml);
            using var reader = XmlReader.Create(stringReader, settings);
            return XDocument.Load(reader);
        }
        catch (XmlException ex)
        {
            throw new CaixaComunicacaoException("Resposta da CEF não é um XML válido.", ex);
        }
    }

    private static IEnumerable<string> Retornos(XElement controle) =>
        controle.Descendants()
            .Where(x => x.Name.LocalName == "RETORNO" && !string.IsNullOrWhiteSpace(x.Value))
            .Select(x => x.Value.Trim());

    private static string? SituacaoDasMensagens(XElement? dados)
    {
        var retorno = dados?.Descendants()
            .Where(x => x.Name.LocalName == "RETORNO")
            .Select(x => SituacaoRegex().Match(x.Value))
            .FirstOrDefault(x => x.Success);

        return retorno?.Groups["situacao"].Value.Trim();
    }

    private static XElement? Filho(XElement? pai, string nome) =>
        pai?.Elements().FirstOrDefault(x => x.Name.LocalName == nome);

    private static string? Texto(XElement? pai, string nome) => Vazio(Filho(pai, nome)?.Value);

    private static long? Long(XElement? pai, string nome) =>
        long.TryParse(Texto(pai, nome), NumberStyles.None, CultureInfo.InvariantCulture, out var valor) && valor > 0
            ? valor
            : null;

    private static decimal? Decimal(XElement? pai, string nome) =>
        decimal.TryParse(Texto(pai, nome), NumberStyles.Number, CultureInfo.InvariantCulture, out var valor)
            ? valor
            : null;

    private static DateTime? DataHora(string? texto) =>
        DateTime.TryParseExact(texto, FormatosDataHora, CultureInfo.InvariantCulture, DateTimeStyles.None, out var valor)
            ? valor
            : null;

    private static bool IsZero(string? codigo) =>
        codigo is not null && codigo.Trim().All(c => c == '0') && codigo.Trim().Length > 0;

    private static string? Vazio(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    [GeneratedRegex(@"SITUACAO DO TITULO\s*=\s*(?<situacao>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex SituacaoRegex();
}
