namespace Integracoes.Caixa;

// Nosso número controlado pelo beneficiário (manual, NE002): 17 dígitos iniciando com "14"
// (1 = registrada, 4 = emissão pelo beneficiário) + sequencial de 15 dígitos.
public static class CaixaNossoNumero
{
    private const long Prefixo = 14_000_000_000_000_000;
    public const long SequencialMaximo = 999_999_999_999_999;

    public static long Gerar(long sequencial)
    {
        if (sequencial is < 1 or > SequencialMaximo)
            throw new ArgumentOutOfRangeException(nameof(sequencial), "Sequencial do nosso número deve estar entre 1 e 999.999.999.999.999.");

        return Prefixo + sequencial;
    }

    public static bool IsValido(long nossoNumero) =>
        nossoNumero > Prefixo && nossoNumero <= Prefixo + SequencialMaximo;
}
