using ControleFinanceiro.Domain.Sugestoes;

namespace ControleFinanceiro.Agente.Vinculacao;

/// <summary>
/// O que foi feito das sugestões aceitas de uma conciliação: as que viraram vínculo, sem perguntar ou pela
/// escolha do usuário, e as que ficaram pendentes, cada lista na ordem das sugestões.
/// </summary>
public sealed record VinculacaoSugestoes(
    IReadOnlyList<VinculoAutomaticoGravado> VinculosAutomaticos,
    IReadOnlyList<VinculoEscolhidoGravado> VinculosEscolhidos,
    IReadOnlyList<SugestaoPendente> Pendentes)
{
    /// <summary>Quantas das sugestões viraram vínculo, dos automáticos e dos escolhidos.</summary>
    public int QuantidadeVinculos => VinculosAutomaticos.Count + VinculosEscolhidos.Count;

    /// <summary>Sem limiar, nenhuma é gravada sem perguntar, e todas ficam pendentes para a pergunta ao usuário.</summary>
    public static VinculacaoSugestoes DeixarPendentes(IEnumerable<SugestaoVinculo> sugestoes)
    {
        SugestaoPendente[] pendentes = sugestoes.Select(sugestao => new SugestaoPendente(sugestao, Falha: null)).ToArray();
        return new VinculacaoSugestoes(VinculosAutomaticos: [], VinculosEscolhidos: [], pendentes);
    }
}
