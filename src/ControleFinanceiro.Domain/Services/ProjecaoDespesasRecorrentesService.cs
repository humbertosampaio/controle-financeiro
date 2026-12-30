using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Projeta a despesa que cada recorrente prevê num mês: a recorrente guarda o padrão que se repete todo mês, e a despesa
/// projetada é a desse padrão num mês de referência. O mesmo mês projetado de novo dá a mesma despesa, com o mesmo id
/// (<see cref="IdDespesa.DaRecorrente"/>).
/// </summary>
public static class ProjecaoDespesasRecorrentesService
{
    /// <summary>A despesa da recorrente no mês, com o cartão dela quando é no crédito.</summary>
    /// <exception cref="ArgumentException">Quando o cartão da recorrente no crédito não está na lista: é bug de quem chama.</exception>
    internal static Despesa Projetar(DespesaRecorrente recorrente, CartoesUsuario cartoesUsuario, MesReferencia mesReferencia)
    {
        if (recorrente.IdCartao is not IdCartao idCartao)
            return ProjetarComPagamentoImediato(recorrente, mesReferencia);

        Cartao cartao = cartoesUsuario.Obter(idCartao)
            .GetValueOrThrow(new ArgumentException("O cartão de uma despesa recorrente não está na lista.", nameof(cartoesUsuario)));

        return ProjetarComPagamentoAdiado(recorrente, cartao, mesReferencia);
    }

    /// <summary>
    /// A despesa do mês de uma recorrente paga sem cartão, ainda pendente: a data e o pagamento projetado ficam no
    /// próprio mês.
    /// </summary>
    /// <remarks>
    /// Lê só a recorrente, mas fica no serviço: movê-lo faria a recorrente criar um agregado de outro tipo, e o par
    /// <see cref="ProjetarComPagamentoAdiado"/> precisa ficar aqui porque lê também o cartão.
    /// </remarks>
    /// <exception cref="ArgumentException">Quando a despesa recorrente é no crédito.</exception>
    public static DespesaSimples ProjetarComPagamentoImediato(DespesaRecorrente despesaRecorrente, MesReferencia mesReferencia)
    {
        if (despesaRecorrente.FormaPagamento == FormaPagamento.Credito)
            throw new ArgumentException("A despesa recorrente no crédito precisa do cartão.", nameof(despesaRecorrente));

        // O Prever só recusa o crédito, que já ficou de fora.
        return DespesaSimples
            .Prever(
                despesaRecorrente.IdUsuario,
                despesaRecorrente.IdBeneficiario,
                despesaRecorrente.Descricao,
                despesaRecorrente.IdCategoria,
                dataOcorrencia: mesReferencia.NoDia(despesaRecorrente.DiaOcorrencia),
                despesaRecorrente.FormaPagamento,
                despesaRecorrente.Valor,
                despesaRecorrente.Id)
            .Value;
    }

    /// <summary>
    /// A despesa do mês de uma recorrente no crédito: o pagamento fica no vencimento do cartão no mês de referência, e
    /// a data, no mês da compra que cai na fatura desse vencimento, de zero a dois meses antes.
    /// </summary>
    /// <param name="cartao">
    /// O cartão da despesa recorrente. A posse foi conferida na criação da recorrente: outro cartão é erro de
    /// quem chama.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Quando a despesa recorrente não é no crédito ou o cartão não é o dela.
    /// </exception>
    public static DespesaAdiada ProjetarComPagamentoAdiado(
        DespesaRecorrente despesaRecorrente,
        Cartao cartao,
        MesReferencia mesReferencia)
    {
        if (despesaRecorrente.FormaPagamento != FormaPagamento.Credito)
            throw new ArgumentException("Só a despesa recorrente no crédito tem cartão.", nameof(despesaRecorrente));

        if (cartao.Id != despesaRecorrente.IdCartao)
            throw new ArgumentException("O cartão não é o da despesa recorrente.", nameof(cartao));

        return DespesaAdiada.Prever(
            despesaRecorrente.IdUsuario,
            despesaRecorrente.IdBeneficiario,
            despesaRecorrente.Descricao,
            despesaRecorrente.IdCategoria,
            dataOcorrencia: cartao.DataOcorrenciaQueVenceEm(mesReferencia, despesaRecorrente.DiaOcorrencia),
            despesaRecorrente.Valor,
            cartao.Id,
            cartao.ObterVencimentoNoMes(mesReferencia),
            despesaRecorrente.Id);
    }
}
