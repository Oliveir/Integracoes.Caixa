using System.Net;
using System.Text;
using Integracoes.Caixa.Modelos;

namespace Integracoes.Caixa.Tests;

public class CaixaCobrancaClientTests
{
    private static readonly CaixaBeneficiario Beneficiario = new(123456, "12345678000195", "1679");

    [Fact]
    public async Task ConsultarAsync_EnviaPostComSoapActionDaConsulta()
    {
        var handler = new HandlerFalso(HttpStatusCode.OK, RespostaConsulta);
        var client = Criar(handler);

        var resultado = await client.ConsultarAsync(Beneficiario, 14000000000000123);

        Assert.Equal(CaixaSituacaoBoleto.EmAberto, resultado.Situacao);
        Assert.Equal(HttpMethod.Post, handler.Metodo);
        Assert.Equal("https://barramento.caixa.gov.br/sibar/ConsultaCobrancaBancaria/Boleto", handler.Url);
        Assert.Equal("\"http://caixa.gov.br/sibar/consulta_cobranca_bancaria/boleto/NewOperation\"", handler.SoapAction);
        Assert.Contains("<OPERACAO>CONSULTA_BOLETO</OPERACAO>", handler.Corpo);
        Assert.StartsWith("text/xml", handler.ContentType);
    }

    [Fact]
    public async Task CancelarAsync_UsaEnderecoDeManutencaoEOperacaoBaixa()
    {
        var handler = new HandlerFalso(HttpStatusCode.OK, RespostaManutencaoOk);
        var client = Criar(handler);

        var resultado = await client.CancelarAsync(Beneficiario, 14000000000000123);

        Assert.True(resultado.Sucesso);
        Assert.Equal("https://barramento.caixa.gov.br/sibar/ManutencaoCobrancaBancaria/Boleto/Externo", handler.Url);
        Assert.Equal("\"BaixaBoleto\"", handler.SoapAction);
        Assert.Contains("<OPERACAO>BAIXA_BOLETO</OPERACAO>", handler.Corpo);
    }

    [Fact]
    public async Task HttpDeErroSemFault_LancaFalhaDeComunicacao()
    {
        var client = Criar(new HandlerFalso(HttpStatusCode.BadGateway, "gateway"));

        await Assert.ThrowsAsync<CaixaComunicacaoException>(() =>
            client.CancelarAsync(Beneficiario, 14000000000000123));
    }

    [Fact]
    public async Task FalhaDeRede_LancaFalhaDeComunicacao()
    {
        var client = Criar(new HandlerFalso(new HttpRequestException("sem rede")));

        await Assert.ThrowsAsync<CaixaComunicacaoException>(() =>
            client.ConsultarAsync(Beneficiario, 14000000000000123));
    }

    private static CaixaCobrancaClient Criar(HttpMessageHandler handler) =>
        new(new HttpClient(handler), new CaixaCobrancaOptions(), () => new DateTime(2026, 12, 8, 10, 0, 0));

    private const string RespostaManutencaoOk = """
        <soapenv:Envelope xmlns:soapenv="http://schemas.xmlsoap.org/soap/envelope/"><soapenv:Body>
        <m:SERVICO_SAIDA xmlns:m="http://caixa.gov.br/sibar/manutencao_cobranca_bancaria/boleto/externo">
        <COD_RETORNO>00</COD_RETORNO><ORIGEM_RETORNO>X</ORIGEM_RETORNO><MSG_RETORNO/>
        <DADOS><CONTROLE_NEGOCIAL><COD_RETORNO>0</COD_RETORNO></CONTROLE_NEGOCIAL></DADOS>
        </m:SERVICO_SAIDA></soapenv:Body></soapenv:Envelope>
        """;

    private const string RespostaConsulta = """
        <soapenv:Envelope xmlns:soapenv="http://schemas.xmlsoap.org/soap/envelope/"><soapenv:Body>
        <c:SERVICO_SAIDA xmlns:c="http://caixa.gov.br/sibar/consulta_cobranca_bancaria/boleto">
        <COD_RETORNO>00</COD_RETORNO><ORIGEM_RETORNO>X</ORIGEM_RETORNO><MSG_RETORNO/>
        <DADOS><CONTROLE_NEGOCIAL><COD_RETORNO>0</COD_RETORNO></CONTROLE_NEGOCIAL>
        <CONSULTA_BOLETO><TITULO><SITUACAO>EM ABERTO</SITUACAO></TITULO></CONSULTA_BOLETO></DADOS>
        </c:SERVICO_SAIDA></soapenv:Body></soapenv:Envelope>
        """;

    private sealed class HandlerFalso : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _resposta = string.Empty;
        private readonly Exception? _erro;

        public HandlerFalso(HttpStatusCode status, string resposta)
        {
            _status = status;
            _resposta = resposta;
        }

        public HandlerFalso(Exception erro) => _erro = erro;

        public HttpMethod? Metodo { get; private set; }
        public string? Url { get; private set; }
        public string? SoapAction { get; private set; }
        public string? ContentType { get; private set; }
        public string Corpo { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_erro is not null)
                throw _erro;

            Metodo = request.Method;
            Url = request.RequestUri?.ToString();
            SoapAction = request.Headers.TryGetValues("SOAPAction", out var valores) ? valores.Single() : null;
            ContentType = request.Content?.Headers.ContentType?.ToString();
            Corpo = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(_status) { Content = new StringContent(_resposta, Encoding.UTF8, "text/xml") };
        }
    }
}
