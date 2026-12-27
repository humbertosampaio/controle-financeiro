using Microsoft.Extensions.AI;

namespace ControleFinanceiro.Agente.Vinculacao;

/// <summary>
/// A ferramenta do servidor que grava sem perguntar, já aberta. Só o código do agente a chama, depois da conversa: a
/// conversa não recebe este tipo, e o modelo nunca a vê.
/// </summary>
public sealed class FerramentasVinculacao
{
    /// <param name="vincularAutomaticamente">Grava o vínculo de uma sugestão que atingiu o limiar.</param>
    public FerramentasVinculacao(AIFunction vincularAutomaticamente)
    {
        VincularAutomaticamente = vincularAutomaticamente;
    }

    public AIFunction VincularAutomaticamente { get; }
}
