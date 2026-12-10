using Integracoes.Caixa.Modelos;
using Integracoes.Caixa.Soap;

namespace Integracoes.Caixa.Tests;

public class CaixaSoapParserTests
{
    [Fact]
    public void LerInclusao_Sucesso_TrazDadosDoBoletoEPix()
    {
        var xml = Saida("manutencaocobrancabancaria", "http://caixa.gov.br/sibar/manutencao_cobranca_bancaria/boleto/externo", """
            <DADOS>
              <CONTROLE_NEGOCIAL>
                <ORIGEM_RETORNO>SIGCB</ORIGEM_RETORNO>
                <COD_RETORNO>0</COD_RETORNO>
                <MENSAGENS><RETORNO>(0) OPERACAO EFETUADA</RETORNO></MENSAGENS>
              </CONTROLE_NEGOCIAL>
              <INCLUI_BOLETO>
                <CODIGO_BARRAS>10491000000000000000000000000000000000000000</CODIGO_BARRAS>
                <LINHA_DIGITAVEL>10490000000000000000000000000000000000000000000</LINHA_DIGITAVEL>
                <NOSSO_NUMERO>14000000000000123</NOSSO_NUMERO>
                <URL>https://boletoonline.caixa.gov.br/ecobranca/SIGCB/imprimir/0123456/14000000000000123</URL>
                <QRCODE>00020101021226PIXCOPIAECOLA</QRCODE>
                <URL_QRCODE>https://boletoonline.caixa.gov.br/ecobranca/SIGCB/imprimir/0123456/14000000000000123/qrcode</URL_QRCODE>
              </INCLUI_BOLETO>
            </DADOS>
            """);

        var resultado = CaixaSoapParser.LerInclusao(xml);

        Assert.True(resultado.Sucesso);
        Assert.Equal(14000000000000123, resultado.NossoNumero);
        Assert.Equal("00020101021226PIXCOPIAECOLA", resultado.PixCopiaECola);
        Assert.EndsWith("/14000000000000123", resultado.UrlBoleto);
        Assert.EndsWith("/qrcode", resultado.UrlQrCode);
        Assert.Equal(47, resultado.LinhaDigitavel!.Length);
    }

    [Fact]
    public void LerInclusao_RecusaDeNegocio_VoltaSemSucessoComMensagemDaCaixa()
    {
        var xml = Saida("manutencaocobrancabancaria", "http://caixa.gov.br/sibar/manutencao_cobranca_bancaria/boleto/externo", """
            <DADOS>
              <CONTROLE_NEGOCIAL>
                <ORIGEM_RETORNO>SIGCB</ORIGEM_RETORNO>
                <COD_RETORNO>1</COD_RETORNO>
                <MENSAGENS><RETORNO>(54) OPERACAO NAO PERMITIDA - HASH DIVERGENTE</RETORNO></MENSAGENS>
              </CONTROLE_NEGOCIAL>
            </DADOS>
            """);

        var resultado = CaixaSoapParser.LerInclusao(xml);

        Assert.False(resultado.Sucesso);
        Assert.Equal("1", resultado.CodigoRetorno);
        Assert.Equal("(54) OPERACAO NAO PERMITIDA - HASH DIVERGENTE", resultado.Mensagem);
        Assert.Null(resultado.NossoNumero);
    }

    [Fact]
    public void LerInclusao_ErroDoBarramento_LancaFalhaDeComunicacao()
    {
        var xml = Saida("manutencaocobrancabancaria", "http://caixa.gov.br/sibar/manutencao_cobranca_bancaria/boleto/externo",
            dados: string.Empty, codigoBarramento: "X5", mensagemBarramento: "TEMPO EXPIRADO");

        var ex = Assert.Throws<CaixaComunicacaoException>(() => CaixaSoapParser.LerInclusao(xml));
        Assert.Contains("X5", ex.Message);
    }

    [Fact]
    public void LerBaixa_SoapFault_LancaFalhaDeComunicacao()
    {
        const string xml = """
            <soapenv:Envelope xmlns:soapenv="http://schemas.xmlsoap.org/soap/envelope/">
              <soapenv:Body>
                <soapenv:Fault><faultcode>soapenv:Server</faultcode><faultstring>Servico indisponivel</faultstring></soapenv:Fault>
              </soapenv:Body>
            </soapenv:Envelope>
            """;

        var ex = Assert.Throws<CaixaComunicacaoException>(() => CaixaSoapParser.LerBaixa(xml));
        Assert.Contains("Servico indisponivel", ex.Message);
    }

    [Fact]
    public void Ler_RespostaComDtd_ERecusada()
    {
        const string xml = """<?xml version="1.0"?><!DOCTYPE x [<!ENTITY e "x">]><x>&e;</x>""";

        Assert.Throws<CaixaComunicacaoException>(() => CaixaSoapParser.LerBaixa(xml));
    }

    [Fact]
    public void LerConsulta_Liquidado_TrazValorEDataDoPagamento()
    {
        var xml = Saida("consultacobrancabancaria", "http://caixa.gov.br/sibar/consulta_cobranca_bancaria/boleto", """
            <DADOS>
              <CONTROLE_NEGOCIAL>
                <COD_RETORNO>0</COD_RETORNO>
                <MENSAGENS><RETORNO>(0) OPERACAO EFETUADA</RETORNO></MENSAGENS>
              </CONTROLE_NEGOCIAL>
              <CONSULTA_BOLETO>
                <TITULO>
                  <NUMERO_DOCUMENTO>CR000000045</NUMERO_DOCUMENTO>
                  <VALOR>150.75</VALOR>
                  <VALOR_PAGO>152.35</VALOR_PAGO>
                  <DATA_HORA_PAGAMENTO>2027-01-26 14:05:00</DATA_HORA_PAGAMENTO>
                  <SITUACAO>LIQUIDADO</SITUACAO>
                </TITULO>
              </CONSULTA_BOLETO>
            </DADOS>
            """);

        var resultado = CaixaSoapParser.LerConsulta(xml);

        Assert.True(resultado.Sucesso);
        Assert.Equal(CaixaSituacaoBoleto.Liquidado, resultado.Situacao);
        Assert.Equal(152.35m, resultado.ValorPago);
        Assert.Equal(new DateTime(2027, 1, 26, 14, 5, 0), resultado.DataHoraPagamento);
    }

    [Fact]
    public void LerConsulta_SituacaoSoNaMensagem_EReconhecida()
    {
        var xml = Saida("consultacobrancabancaria", "http://caixa.gov.br/sibar/consulta_cobranca_bancaria/boleto", """
            <DADOS>
              <CONTROLE_NEGOCIAL>
                <COD_RETORNO>0</COD_RETORNO>
                <MENSAGENS><RETORNO>SITUACAO DO TITULO = BAIXA POR DEVOLUCAO</RETORNO></MENSAGENS>
              </CONTROLE_NEGOCIAL>
            </DADOS>
            """);

        var resultado = CaixaSoapParser.LerConsulta(xml);

        Assert.Equal(CaixaSituacaoBoleto.BaixadoPorDevolucao, resultado.Situacao);
        Assert.Null(resultado.ValorPago);
    }

    [Theory]
    [InlineData("EM ABERTO", CaixaSituacaoBoleto.EmAberto)]
    [InlineData("liquidado no cartorio", CaixaSituacaoBoleto.Liquidado)]
    [InlineData("TITULO JA PAGO NO DIA", CaixaSituacaoBoleto.Liquidado)]
    [InlineData("BAIXA POR PROTESTO", CaixaSituacaoBoleto.BaixadoPorProtesto)]
    [InlineData("ENVIADO AO CARTORIO", CaixaSituacaoBoleto.EmCartorio)]
    [InlineData("QUALQUER OUTRA", CaixaSituacaoBoleto.Desconhecida)]
    [InlineData(null, CaixaSituacaoBoleto.Desconhecida)]
    public void MapearSituacao(string? texto, CaixaSituacaoBoleto esperado)
    {
        Assert.Equal(esperado, CaixaSoapParser.MapearSituacao(texto));
    }

    private static string Saida(
        string prefixo,
        string ns,
        string dados,
        string codigoBarramento = "00",
        string mensagemBarramento = "") => $"""
        <soapenv:Envelope xmlns:soapenv="http://schemas.xmlsoap.org/soap/envelope/">
          <soapenv:Body>
            <{prefixo}:SERVICO_SAIDA xmlns:{prefixo}="{ns}" xmlns:sibar_base="http://caixa.gov.br/sibar">
              <sibar_base:HEADER>
                <VERSAO>3.2</VERSAO>
                <OPERACAO>X</OPERACAO>
                <DATA_HORA>20261208103015</DATA_HORA>
              </sibar_base:HEADER>
              <COD_RETORNO>{codigoBarramento}</COD_RETORNO>
              <ORIGEM_RETORNO>BARRAMENTO</ORIGEM_RETORNO>
              <MSG_RETORNO>{mensagemBarramento}</MSG_RETORNO>
              {dados}
            </{prefixo}:SERVICO_SAIDA>
          </soapenv:Body>
        </soapenv:Envelope>
        """;
}
