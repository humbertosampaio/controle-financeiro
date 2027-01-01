using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Sugestoes;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ListarDoMes;

/// <param name="Despesas">As despesas do usuário no mês, gravadas e projetadas, por data de ocorrência e descrição.</param>
public sealed record class ListarDespesasDoMesResponse(IReadOnlyList<ListarDespesasDoMesResponse.Despesa> Despesas)
{
    /// <param name="Id">O mesmo antes e depois de a despesa prevista ser gravada.</param>
    /// <param name="Situacao">
    /// O código da situação no mês: o da <see cref="SituacaoDespesaMes.Prevista"/>, da <see cref="SituacaoDespesaMes.AConferir"/>
    /// ou da <see cref="SituacaoDespesaMes.Registrada"/>.
    /// </param>
    /// <param name="PossuiCompraCandidata">
    /// Verdadeiro quando a despesa está a conferir e alguma compra da fatura pode ser a dela. Contam só as compras que já viraram
    /// despesa avulsa: a que ainda espera o vínculo fica de fora. Na despesa só prevista, a compra se confirma pela rota da ligação;
    /// na já gravada, essa rota a recusa, porque daria duas despesas da recorrente no mês, e a compra continua avulsa.
    /// </param>
    /// <param name="IdCategoria">A própria da despesa ou, sem ela, a do beneficiário; nula quando nenhum dos dois tem.</param>
    /// <param name="FormaPagamento">
    /// O código da forma de pagamento: o do <see cref="FormaPagamento.Pix"/>, do <see cref="FormaPagamento.Credito"/> ou do
    /// <see cref="FormaPagamento.Boleto"/>.
    /// </param>
    /// <param name="IdCartao">Só no crédito.</param>
    /// <param name="IdDespesaRecorrente">A recorrente que prevê a despesa ou a que ela foi ligada depois, quando ela é de uma.</param>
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
    /// <param name="VinculoAutomatico">
    /// O registro do vínculo que o agente fez sem perguntar, só quando foi ele que vinculou a transação do mês à despesa. Nulo
    /// quando não foi o agente que a vinculou, ou quando não há vínculo.
    /// </param>
    /// <param name="Parcela">A parcela do mês, só na despesa parcelada.</param>
    public sealed record class Despesa(
        Guid Id,
        int Situacao,
        bool PossuiCompraCandidata,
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
        ListarDespesasDoMesResponse.VinculoAutomatico? VinculoAutomatico,
        ListarDespesasDoMesResponse.ParcelaDoMes? Parcela);

    /// <param name="Confianca">
    /// O código da confiança do agente: o da <see cref="NivelConfianca.Media"/> ou o da <see cref="NivelConfianca.Alta"/>.
    /// </param>
    /// <param name="Criterios">Os códigos de <see cref="CriterioSugestao"/> que pesaram no vínculo, em ordem crescente.</param>
    public sealed record class VinculoAutomatico(int Confianca, IReadOnlyList<int> Criterios, DateTimeOffset RegistradoEm);

    /// <param name="Total">O total de parcelas da compra.</param>
    public sealed record class ParcelaDoMes(Guid Id, int Numero, int Total);
}
