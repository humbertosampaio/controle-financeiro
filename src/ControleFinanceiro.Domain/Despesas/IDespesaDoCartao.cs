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
    /// Verdadeiro quando a despesa é de um cartão da fatura e a saída só pagou dela pagamentos que vencem no mês da fatura.
    /// </summary>
    bool FoiPagaApenasPelaFatura(FaturaCartao fatura, IdTransacao idSaida);

    /// <summary>
    /// Verdadeiro quando a despesa é de um cartão da fatura e o pagamento que vence no mês dela foi pago por uma saída, a
    /// que pagou a fatura. A parcela nascida paga, sem transação, fica de fora.
    /// </summary>
    bool EstaPagaPelaFatura(FaturaCartao fatura);

    /// <summary>
    /// A saída que pagou o pagamento que vence no mês da fatura, quando a despesa é de um cartão dela. Vazia quando ele está
    /// pendente, quando nasceu pago, sem transação, ou quando a despesa é de outra fatura.
    /// </summary>
    Maybe<IdTransacao> SaidaPagamentoFatura(FaturaCartao fatura);

    /// <summary>
    /// Como fica o pagamento do mês quando a saída paga a fatura que vence nele, com a data dela e o valor cobrado. Vazio
    /// quando a despesa não tem pagamento no mês, quando ele não tem cobrança ou quando não está pendente. A despesa não muda.
    /// </summary>
    Maybe<Pagamento> ObterPagamentoPelaFatura(IdTransacao idSaida, DateOnly dataPagamento, MesReferencia mesReferencia);

    /// <summary>
    /// Paga pela saída que pagou a fatura, com a data dela e o valor cobrado, o pagamento que vence no mês da fatura,
    /// quando a despesa é de um cartão dela e o pagamento tem cobrança e está pendente. Devolve se pagou: fora disso, a
    /// despesa fica como está.
    /// </summary>
    /// <remarks>
    /// Interno, e implementado de forma explícita, porque só o <see cref="Services.PagamentoFaturaService"/> confere a
    /// saída e a fatura.
    /// </remarks>
    internal bool PagarFatura(FaturaCartao fatura, IdTransacao idSaida, DateOnly dataPagamento);

    /// <summary>
    /// Devolve a pendente o que a saída que pagou a fatura pagou, com a cobrança preservada. A despesa que a saída não pagou
    /// falha com <see cref="ErroTransacaoNaoPagouADespesa"/> e fica como está.
    /// </summary>
    /// <remarks>Interno, e implementado de forma explícita, porque só o <see cref="Services.PagamentoFaturaService"/> confere a saída.</remarks>
    internal UnitResult<Erro> DesfazerPagamento(IdTransacao idSaida);

    /// <summary>
    /// Estorna a cobrança da compra: o pagamento dela, pendente ou já pago pela fatura, fica estornado e deixa de apontar
    /// para a saída. A compra que não cobrou esta despesa falha com <see cref="ErroTransacaoNaoCobrouADespesa"/>, e a
    /// cobrança já estornada, com <see cref="ErroCobrancaJaEstornada"/>; na falha, a despesa fica como está.
    /// </summary>
    /// <remarks>
    /// Interno, e implementado de forma explícita, porque só o <see cref="Services.ConciliacaoEstornosService"/> confere que
    /// o estorno é da compra.
    /// </remarks>
    internal UnitResult<Erro> EstornarCobranca(IdTransacao idCompra, IdTransacao idEstorno);
}
