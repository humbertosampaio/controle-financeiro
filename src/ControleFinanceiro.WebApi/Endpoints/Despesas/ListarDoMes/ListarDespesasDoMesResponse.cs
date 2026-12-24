using ControleFinanceiro.Domain.Despesas;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ListarDoMes;

/// <param name="Despesas">As despesas do usuário no mês, por data de ocorrência e descrição.</param>
public sealed record class ListarDespesasDoMesResponse(IReadOnlyList<ListarDespesasDoMesResponse.Despesa> Despesas)
{
    /// <param name="FormaPagamento">
    /// O código da forma de pagamento: o do <see cref="FormaPagamento.Pix"/>, do <see cref="FormaPagamento.Credito"/> ou do
    /// <see cref="FormaPagamento.Boleto"/>.
    /// </param>
    /// <param name="IdCartao">Só no crédito.</param>
    /// <param name="IdDespesaRecorrente">A recorrente que gerou a despesa, quando ela veio de uma.</param>
    /// <param name="ValorProjetado">Na parcelada, o valor da parcela do mês, assim como os demais dados do pagamento.</param>
    /// <param name="ValorEfetivo">O que de fato saiu, só quando está pago.</param>
    /// <param name="StatusPagamento">
    /// O código do status do pagamento: o do <see cref="StatusPagamento.Pendente"/>, do <see cref="StatusPagamento.Pago"/>,
    /// do <see cref="StatusPagamento.Estornado"/>, a compra do cartão devolvida na fatura, ou do
    /// <see cref="StatusPagamento.Cancelado"/>, a parcela que não será cobrada porque uma anterior foi devolvida.
    /// </param>
    /// <param name="IdTransacao">A transação que pagou, só quando uma pagou.</param>
    /// <param name="IdTransacaoCobranca">A compra da fatura que cobrou, só na despesa do cartão cobrada.</param>
    /// <param name="ValorCobrado">O valor da compra da fatura, só na despesa do cartão cobrada.</param>
    /// <param name="IdTransacaoEstorno">A entrada da fatura que devolveu a compra, só na despesa do cartão estornada.</param>
    /// <param name="Parcela">A parcela do mês, só na despesa parcelada.</param>
    public sealed record class Despesa(
        Guid Id,
        Guid IdBeneficiario,
        string Descricao,
        Guid? IdCategoria,
        DateOnly DataOcorrencia,
        int FormaPagamento,
        Guid? IdCartao,
        Guid? IdDespesaRecorrente,
        decimal ValorProjetado,
        decimal? ValorEfetivo,
        int StatusPagamento,
        DateOnly DataPagamentoProjetada,
        DateOnly? DataPagamentoEfetiva,
        Guid? IdTransacao,
        Guid? IdTransacaoCobranca,
        decimal? ValorCobrado,
        Guid? IdTransacaoEstorno,
        ListarDespesasDoMesResponse.ParcelaDoMes? Parcela);

    /// <param name="Total">O total de parcelas da compra.</param>
    public sealed record class ParcelaDoMes(Guid Id, int Numero, int Total);
}
