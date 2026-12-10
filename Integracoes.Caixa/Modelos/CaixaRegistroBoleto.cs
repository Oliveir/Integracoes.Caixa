namespace Integracoes.Caixa.Modelos;

// Dados para registrar (INCLUI_BOLETO) um boleto na CEF.
// NossoNumero: 17 dígitos iniciando com 14 (gerado pelo sistema, ver CaixaNossoNumero).
// NumeroDocumento: identificação do boleto no sistema (até 11 caracteres).
// JurosPorDia: valor fixo de juros por dia de atraso; null = isento.
// DiasDevolucao: dias após o vencimento para a CEF cancelar sozinha o boleto não pago (0 a 999).
public sealed record CaixaRegistroBoleto(
    long NossoNumero,
    string NumeroDocumento,
    DateTime DataEmissao,
    DateTime DataVencimento,
    decimal Valor,
    CaixaPagador Pagador,
    decimal? JurosPorDia,
    int DiasDevolucao);
