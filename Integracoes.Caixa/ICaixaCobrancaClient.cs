using Integracoes.Caixa.Modelos;

namespace Integracoes.Caixa;

// Operações do Web Service de cobrança da CEF usadas pelo sistema.
// Recusa de negócio volta no resultado (Sucesso = false); falha técnica lança CaixaComunicacaoException.
public interface ICaixaCobrancaClient
{
    Task<CaixaRegistroBoletoResultado> RegistrarAsync(
        CaixaBeneficiario beneficiario,
        CaixaRegistroBoleto boleto,
        CancellationToken ct = default);

    // BAIXA_BOLETO da CEF: cancela o boleto no banco (não é registro de pagamento).
    Task<CaixaRetorno> CancelarAsync(
        CaixaBeneficiario beneficiario,
        long nossoNumero,
        CancellationToken ct = default);

    // A situação pode vir preenchida mesmo com Sucesso = false (a CEF informa a situação na mensagem).
    Task<CaixaConsultaBoletoResultado> ConsultarAsync(
        CaixaBeneficiario beneficiario,
        long nossoNumero,
        CancellationToken ct = default);
}
