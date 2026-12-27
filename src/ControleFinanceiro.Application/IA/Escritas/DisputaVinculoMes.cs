using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Application.IA.Escritas;

/// <summary>As saídas e as despesas que disputam os vínculos de um mês.</summary>
/// <param name="SaidasLivres">As saídas, da conta e do cartão, que nenhuma despesa nem transferência própria usa.</param>
/// <param name="DespesasPendentes">As despesas que aguardam vínculo no mês.</param>
public sealed record DisputaVinculoMes(IReadOnlyList<Transacao> SaidasLivres, IReadOnlyList<Despesa> DespesasPendentes);
