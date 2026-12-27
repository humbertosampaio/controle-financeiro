using ControleFinanceiro.Agente.Vinculacao;

namespace ControleFinanceiro.Agente.Cli;

/// <summary>Escreve cada vínculo gravado no stdout, numa linha JSON, assim que o servidor o grava.</summary>
public sealed class DestinoVinculosConsole : IDestinoVinculos
{
    public async Task EntregarAsync(VinculoAutomaticoGravado vinculo) => await Console.Out.WriteLineAsync(SaidaConsole.Linha(vinculo));
}
