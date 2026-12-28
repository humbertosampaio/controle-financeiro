using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>O que uma conciliação dos estornos fez.</summary>
/// <param name="ComCobranca">Os estornos que a conciliação registrou na cobrança que devolveram.</param>
/// <param name="SemCobranca">
/// Os estornos que continuam sem cobrança: nenhuma compra da fatura casa com eles, mais de uma casa, ou a compra ainda
/// não tem despesa. Serão tentados de novo na próxima chamada.
/// </param>
public sealed record class ConciliacaoEstornos(IReadOnlyList<TransacaoCartao> ComCobranca, IReadOnlyList<TransacaoCartao> SemCobranca);
