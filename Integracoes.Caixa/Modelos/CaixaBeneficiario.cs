namespace Integracoes.Caixa.Modelos;

// Dados do convênio do beneficiário (cooperativa) na CEF.
// Agencia: agência de relacionamento com 4 posições, sem DV (campo UNIDADE do header).
public sealed record CaixaBeneficiario(int CodigoBeneficiario, string CpfCnpj, string? Agencia = null);
