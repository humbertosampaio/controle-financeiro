using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>O que uma conciliação das parcelas fez.</summary>
/// <param name="Vinculadas">As transações que foram vinculadas a uma parcela.</param>
/// <param name="SemParcela">
/// As transações candidatas que não acharam parcela livre que as aceite (o vínculo desfeito não se refaz), ou têm um
/// texto que ainda não é alias de nenhum beneficiário, e serão tentadas de novo na próxima chamada.
/// </param>
public sealed record class ConciliacaoParcelas(IReadOnlyList<TransacaoCartao> Vinculadas, IReadOnlyList<TransacaoCartao> SemParcela);
