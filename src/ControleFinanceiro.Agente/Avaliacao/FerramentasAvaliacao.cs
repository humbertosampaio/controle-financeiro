using ControleFinanceiro.Agente.Conversa;
using Microsoft.Extensions.AI;

namespace ControleFinanceiro.Agente.Avaliacao;

/// <summary>As ferramentas do servidor em modo de avaliação, já abertas: as da conciliação e o gabarito.</summary>
public sealed class FerramentasAvaliacao
{
    /// <param name="conciliacao">As mesmas da conciliação de verdade: a conversa com o modelo não muda.</param>
    /// <param name="gabarito">Os vínculos conciliados do mês, que só o agente chama: o resultado não vai ao modelo.</param>
    public FerramentasAvaliacao(FerramentasConciliacao conciliacao, AIFunction gabarito)
    {
        Conciliacao = conciliacao;
        Gabarito = gabarito;
    }

    public FerramentasConciliacao Conciliacao { get; }

    public AIFunction Gabarito { get; }
}
