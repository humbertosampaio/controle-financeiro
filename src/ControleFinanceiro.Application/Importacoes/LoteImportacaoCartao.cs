using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Application.Importacoes;

/// <summary>O que um cartão acrescenta à importação de uma fatura, montado antes de gravar.</summary>
/// <param name="Transacoes">As transações das compras do cartão, novas ou não: a gravação só acrescenta as novas.</param>
/// <param name="DespesasParceladas">As despesas das compras parceladas que ainda não existem.</param>
internal sealed record class LoteImportacaoCartao(
    Cartao Cartao,
    ImportacaoFatura Importacao,
    IReadOnlyList<TransacaoCartao> Transacoes,
    IReadOnlyList<DespesaParcelada> DespesasParceladas);
