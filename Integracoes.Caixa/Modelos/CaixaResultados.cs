namespace Integracoes.Caixa.Modelos;

// Resposta de negócio da CEF. Sucesso = false quando a CEF recusou a operação (ex.: hash divergente,
// beneficiário sem autorização); a mensagem vem da própria CEF. Falha de comunicação não chega aqui:
// vira CaixaComunicacaoException.
public record CaixaRetorno(bool Sucesso, string? CodigoRetorno, string? Mensagem);

public sealed record CaixaRegistroBoletoResultado(
    bool Sucesso,
    string? CodigoRetorno,
    string? Mensagem,
    string? CodigoBarras,
    string? LinhaDigitavel,
    long? NossoNumero,
    string? UrlBoleto,
    string? PixCopiaECola,
    string? UrlQrCode)
    : CaixaRetorno(Sucesso, CodigoRetorno, Mensagem);

public sealed record CaixaConsultaBoletoResultado(
    bool Sucesso,
    string? CodigoRetorno,
    string? Mensagem,
    CaixaSituacaoBoleto Situacao,
    string? SituacaoTexto,
    decimal? ValorPago,
    DateTime? DataHoraPagamento,
    string? DataHoraPagamentoTexto,
    string? UrlBoleto,
    string? LinhaDigitavel)
    : CaixaRetorno(Sucesso, CodigoRetorno, Mensagem);

public enum CaixaSituacaoBoleto
{
    Desconhecida = 0,
    EmAberto = 1,
    Liquidado = 2,
    BaixadoPorDevolucao = 3,
    BaixadoPorProtesto = 4,
    BaixadoPorEstorno = 5,
    EmCartorio = 6
}
