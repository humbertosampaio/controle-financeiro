using Microsoft.Extensions.AI;

namespace ControleFinanceiro.Agente.Vinculacao;

/// <summary>
/// As ferramentas do servidor com que o usuário confirma uma sugestão pendente, já abertas. Só o código do agente as chama,
/// depois da conversa, e o resultado delas não vai ao modelo.
/// </summary>
public sealed class FerramentasConfirmacao
{
    /// <param name="preverVinculo">Devolve o resumo que o usuário lê.</param>
    /// <param name="confirmarVinculo">Grava o vínculo do resumo que o usuário escolheu.</param>
    public FerramentasConfirmacao(AIFunction preverVinculo, AIFunction confirmarVinculo)
    {
        PreverVinculo = preverVinculo;
        ConfirmarVinculo = confirmarVinculo;
    }

    public AIFunction PreverVinculo { get; }

    public AIFunction ConfirmarVinculo { get; }
}
