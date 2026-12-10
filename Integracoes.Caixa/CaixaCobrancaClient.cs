using System.Net.Http.Headers;
using System.Text;
using System.Xml.Linq;
using Integracoes.Caixa.Modelos;
using Integracoes.Caixa.Soap;

namespace Integracoes.Caixa;

// Cliente HTTP do Web Service SOAP da CEF. O HttpClient vem de fora (IHttpClientFactory no host).
public sealed class CaixaCobrancaClient : ICaixaCobrancaClient
{
    // SOAPAction de cada operação, como está nos WSDL oficiais.
    private const string SoapActionInclui = "IncluiBoleto";
    private const string SoapActionBaixa = "BaixaBoleto";
    private const string SoapActionConsulta = "http://caixa.gov.br/sibar/consulta_cobranca_bancaria/boleto/NewOperation";

    private readonly HttpClient _httpClient;
    private readonly CaixaCobrancaOptions _options;
    private readonly CaixaSoapBuilder _builder;
    private readonly Func<DateTime> _agora;

    public CaixaCobrancaClient(HttpClient httpClient, CaixaCobrancaOptions options)
        : this(httpClient, options, () => DateTime.Now)
    {
    }

    internal CaixaCobrancaClient(HttpClient httpClient, CaixaCobrancaOptions options, Func<DateTime> agora)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _builder = new CaixaSoapBuilder(options);
        _agora = agora;
    }

    public async Task<CaixaRegistroBoletoResultado> RegistrarAsync(
        CaixaBeneficiario beneficiario,
        CaixaRegistroBoleto boleto,
        CancellationToken ct = default)
    {
        var envelope = _builder.Incluir(beneficiario, boleto, _agora());
        var resposta = await EnviarAsync(_options.UrlManutencao, SoapActionInclui, envelope, ct);

        return CaixaSoapParser.LerInclusao(resposta);
    }

    public async Task<CaixaRetorno> CancelarAsync(
        CaixaBeneficiario beneficiario,
        long nossoNumero,
        CancellationToken ct = default)
    {
        var envelope = _builder.Baixar(beneficiario, nossoNumero, _agora());
        var resposta = await EnviarAsync(_options.UrlManutencao, SoapActionBaixa, envelope, ct);

        return CaixaSoapParser.LerBaixa(resposta);
    }

    public async Task<CaixaConsultaBoletoResultado> ConsultarAsync(
        CaixaBeneficiario beneficiario,
        long nossoNumero,
        CancellationToken ct = default)
    {
        var envelope = _builder.Consultar(beneficiario, nossoNumero, _agora());
        var resposta = await EnviarAsync(_options.UrlConsulta, SoapActionConsulta, envelope, ct);

        return CaixaSoapParser.LerConsulta(resposta);
    }

    private async Task<string> EnviarAsync(string url, string soapAction, XDocument envelope, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSegundos));

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(Serializar(envelope), Encoding.UTF8, "text/xml")
        };
        request.Headers.Add("SOAPAction", $"\"{soapAction}\"");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/xml"));

        try
        {
            using var response = await _httpClient.SendAsync(request, timeout.Token);
            var corpo = await response.Content.ReadAsStringAsync(timeout.Token);

            // Erro de negócio volta com HTTP 200; SOAP Fault costuma vir com 500 e é tratado pelo parser.
            if (!response.IsSuccessStatusCode && !corpo.Contains("Fault", StringComparison.Ordinal))
                throw new CaixaComunicacaoException($"CEF respondeu HTTP {(int)response.StatusCode}.");

            return corpo;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new CaixaComunicacaoException("Tempo de resposta da CEF esgotado.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new CaixaComunicacaoException("Falha de comunicação com a CEF.", ex);
        }
    }

    internal static string Serializar(XDocument envelope)
    {
        using var writer = new Utf8StringWriter();
        envelope.Save(writer, SaveOptions.DisableFormatting);
        return writer.ToString();
    }

    private sealed class Utf8StringWriter : StringWriter
    {
        public override Encoding Encoding => new UTF8Encoding(false);
    }
}
