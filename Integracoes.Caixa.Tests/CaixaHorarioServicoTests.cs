namespace Integracoes.Caixa.Tests;

public class CaixaHorarioServicoTests
{
    [Theory]
    [InlineData("2026-12-08 08:00", true)]   // terça, abertura
    [InlineData("2026-12-08 21:59", true)]
    [InlineData("2026-12-08 22:00", false)]  // fechamento
    [InlineData("2026-12-08 07:59", false)]
    [InlineData("2026-12-12 10:00", false)]  // sábado
    [InlineData("2026-12-13 10:00", false)]  // domingo
    public void EstaDisponivel(string agora, bool esperado)
    {
        Assert.Equal(esperado, CaixaHorarioServico.EstaDisponivel(DateTime.Parse(agora, System.Globalization.CultureInfo.InvariantCulture)));
    }
}
