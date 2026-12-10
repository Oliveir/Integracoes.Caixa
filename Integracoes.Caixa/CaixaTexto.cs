using System.Globalization;
using System.Text;

namespace Integracoes.Caixa;

// Normalização de texto para o Web Service (manual, item 2.3): maiúsculas, sem acento, só os
// caracteres admitidos; os demais viram espaço. Corta no tamanho máximo do campo do XSD.
internal static class CaixaTexto
{
    private const string Permitidos = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789,/()*&\"=-+!:?<>.;_ ";

    public static string Normalizar(string? valor, int tamanhoMaximo)
    {
        if (string.IsNullOrWhiteSpace(valor))
            return string.Empty;

        var semAcento = RemoverAcentos(valor.Trim().ToUpperInvariant());
        var builder = new StringBuilder(semAcento.Length);

        foreach (var c in semAcento)
            builder.Append(Permitidos.Contains(c) ? c : ' ');

        var normalizado = string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));

        return normalizado.Length > tamanhoMaximo
            ? normalizado[..tamanhoMaximo].TrimEnd()
            : normalizado;
    }

    public static string SomenteDigitos(string? valor) =>
        string.IsNullOrEmpty(valor)
            ? string.Empty
            : new string(valor.Where(char.IsAsciiDigit).ToArray());

    public static long Centavos(decimal valor) =>
        (long)Math.Round(valor * 100m, 0, MidpointRounding.AwayFromZero);

    public static string Decimal2(decimal valor) =>
        Math.Round(valor, 2, MidpointRounding.AwayFromZero).ToString("0.00", CultureInfo.InvariantCulture);

    public static string Data(DateTime data) =>
        data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string RemoverAcentos(string valor)
    {
        var decomposto = valor.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposto.Length);

        foreach (var c in decomposto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                builder.Append(c);
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
