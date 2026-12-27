using ControleFinanceiro.Domain.Sugestoes;

namespace ControleFinanceiro.Agente.Vinculacao;

/// <summary>
/// O que foi feito das sugestões aceitas de uma conciliação: as que viraram vínculo e as que ficaram pendentes, cada lista
/// na ordem das sugestões.
/// </summary>
public sealed record VinculacaoSugestoes(IReadOnlyList<VinculoAutomaticoGravado> VinculosAutomaticos, IReadOnlyList<SugestaoPendente> Pendentes)
{
    /// <summary>Sem limiar, nenhuma é gravada, e todas ficam pendentes.</summary>
    public static VinculacaoSugestoes DeixarPendentes(IEnumerable<SugestaoVinculo> sugestoes)
    {
        SugestaoPendente[] pendentes = sugestoes.Select(sugestao => new SugestaoPendente(sugestao, Falha: null)).ToArray();
        return new VinculacaoSugestoes(VinculosAutomaticos: [], pendentes);
    }
}
