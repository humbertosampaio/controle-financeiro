using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// A despesa lançada na fatura de um cartão, a adiada e a parcelada: a compra do cartão a cobra, e a saída da conta que
/// paga a fatura a paga.
/// </summary>
public interface IDespesaDoCartao
{
    IdCartao IdCartao { get; }

    /// <summary>
    /// Verdadeiro quando uma cobrança estornada da despesa guarda a transação, como a compra devolvida ou como o estorno.
    /// </summary>
    bool TemEstornoCom(IdTransacao idTransacao);

    /// <summary>
    /// Como fica o pagamento do mês quando a saída paga a fatura que vence nele, com a data dela e o valor cobrado. Vazio
    /// quando a despesa não tem pagamento no mês, quando ele não tem cobrança ou quando não está pendente. A despesa não muda.
    /// </summary>
    Maybe<Pagamento> ObterPagamentoPelaFatura(IdTransacao idSaida, DateOnly dataPagamento, MesReferencia mesReferencia);

    /// <summary>
    /// Estorna a cobrança da compra: o pagamento dela, pendente ou nascido pago, fica estornado. A compra que não cobrou
    /// esta despesa falha com <see cref="ErroTransacaoNaoCobrouADespesa"/>, e a cobrança já estornada, com
    /// <see cref="ErroCobrancaJaEstornada"/>; na falha, a despesa fica como está.
    /// </summary>
    /// <remarks>
    /// Interno, e implementado de forma explícita, porque só o <see cref="Services.ConciliacaoEstornosService"/> confere que
    /// o estorno é da compra.
    /// </remarks>
    internal UnitResult<Erro> EstornarCobranca(IdTransacao idCompra, IdTransacao idEstorno);
}
