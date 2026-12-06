using Microsoft.Extensions.AI;

namespace ControleFinanceiro.Agente.Conversa;

/// <summary>As ferramentas do servidor que uma conciliação usa, já abertas.</summary>
public sealed class FerramentasConciliacao
{
    /// <param name="leitura">As listagens que o modelo recebe e chama.</param>
    /// <param name="preverVinculo">A prévia do vínculo, que só o agente chama: o resultado não vai ao modelo.</param>
    public FerramentasConciliacao(IReadOnlyList<AIFunction> leitura, AIFunction preverVinculo)
    {
        Leitura = leitura;
        PreverVinculo = preverVinculo;
    }

    public IReadOnlyList<AIFunction> Leitura { get; }

    public AIFunction PreverVinculo { get; }
}
