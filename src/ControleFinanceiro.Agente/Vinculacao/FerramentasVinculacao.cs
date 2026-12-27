using Microsoft.Extensions.AI;

namespace ControleFinanceiro.Agente.Vinculacao;

/// <summary>
/// As ferramentas do servidor que gravam, já abertas. Só o código do agente as chama, depois da conversa: a conversa não
/// recebe este tipo, e o modelo nunca as vê.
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
