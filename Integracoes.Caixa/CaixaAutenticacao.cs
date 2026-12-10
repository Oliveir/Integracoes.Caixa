using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Integracoes.Caixa;

// Campo AUTENTICACAO do header (manual, item 4.3): SHA-256 em Base64 da cadeia de 61 posições
// código do beneficiário (7) + nosso número (17) + vencimento DDMMAAAA (8) + valor em centavos (15)
// + CPF/CNPJ do beneficiário (14). Na consulta e no cancelamento (baixa), vencimento e valor vão zerados.
public static class CaixaAutenticacao
{
    public static string Calcular(
        int codigoBeneficiario,
        long nossoNumero,
        string cpfCnpjBeneficiario,
        DateTime? dataVencimento = null,
        decimal? valor = null)
    {
        var texto = MontarTexto(codigoBeneficiario, nossoNumero, cpfCnpjBeneficiario, dataVencimento, valor);

        return Convert.ToBase64String(SHA256.HashData(Encoding.Latin1.GetBytes(texto)));
    }

    public static string MontarTexto(
        int codigoBeneficiario,
        long nossoNumero,
        string cpfCnpjBeneficiario,
        DateTime? dataVencimento = null,
        decimal? valor = null)
    {
        if (codigoBeneficiario is < 0 or > 9_999_999)
            throw new ArgumentOutOfRangeException(nameof(codigoBeneficiario), "Código do beneficiário deve ter até 7 dígitos.");

        if (nossoNumero is < 0 or > 99_999_999_999_999_999)
            throw new ArgumentOutOfRangeException(nameof(nossoNumero), "Nosso número deve ter até 17 dígitos.");

        var documento = CaixaTexto.SomenteDigitos(cpfCnpjBeneficiario);

        if (documento.Length is not (11 or 14))
            throw new ArgumentException("CPF/CNPJ do beneficiário inválido.", nameof(cpfCnpjBeneficiario));

        var vencimento = dataVencimento?.ToString("ddMMyyyy", CultureInfo.InvariantCulture) ?? new string('0', 8);
        var centavos = valor.HasValue ? CaixaTexto.Centavos(valor.Value) : 0L;

        return string.Concat(
            codigoBeneficiario.ToString("D7", CultureInfo.InvariantCulture),
            nossoNumero.ToString("D17", CultureInfo.InvariantCulture),
            vencimento,
            centavos.ToString("D15", CultureInfo.InvariantCulture),
            documento.PadLeft(14, '0'));
    }
}
