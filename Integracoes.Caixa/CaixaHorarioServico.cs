namespace Integracoes.Caixa;

// Grade de disponibilidade do Web Service (manual, item 4.4): dias úteis das 8h às 22h.
// A tabela de sábado, domingo e feriado do manual é ambígua; por segurança a tarefa automática só roda em
// dias úteis (segunda a sexta). Feriados não são conhecidos aqui: a CEF recusa e o boleto fica na fila.
public static class CaixaHorarioServico
{
    public static readonly TimeSpan Inicio = TimeSpan.FromHours(8);
    public static readonly TimeSpan Fim = TimeSpan.FromHours(22);

    public static bool EstaDisponivel(DateTime agora) =>
        agora.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) &&
        agora.TimeOfDay >= Inicio &&
        agora.TimeOfDay < Fim;
}
