using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Domain.Sugestoes;

namespace ControleFinanceiro.Agente.Cli;

/// <summary>Escreve cada sugestão aceita no stdout, numa linha JSON, assim que o modelo a registra.</summary>
public sealed class DestinoSugestoesConsole : IDestinoSugestoes
{
    public async Task EntregarAsync(SugestaoVinculo sugestao, CancellationToken cancellationToken)
    {
        await Console.Out.WriteLineAsync(SaidaConsole.Linha(sugestao).AsMemory(), cancellationToken);
    }
}
