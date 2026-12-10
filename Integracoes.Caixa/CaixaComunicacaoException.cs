namespace Integracoes.Caixa;

// Falha técnica ao falar com a CEF (rede, timeout, HTTP de erro, resposta ilegível).
// A operação pode ser tentada de novo; recusa de negócio não usa esta exceção.
public sealed class CaixaComunicacaoException : Exception
{
    public CaixaComunicacaoException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
