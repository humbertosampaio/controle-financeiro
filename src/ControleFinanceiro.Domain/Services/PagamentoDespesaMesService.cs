using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Diz como está o pagamento de uma despesa num mês. O pagamento da fatura é gravado uma vez, no
/// <see cref="PagamentoFatura"/>, e é aqui que ele vale para cada despesa que a fatura cobrou.
/// </summary>
public static class PagamentoDespesaMesService
{
    /// <summary>
    /// O pagamento da despesa no mês, pago pela saída da fatura quando um pagamento cobre o cartão dela no mês e a despesa
    /// tem cobrança e está pendente. Nos demais casos, é o que a própria despesa guarda, vazio quando ela não tem pagamento
    /// no mês. A despesa não muda.
    /// </summary>
    /// <param name="pagamentosFaturas">Todos os pagamentos de fatura do dono da despesa.</param>
    /// <exception cref="ArgumentException">Quando os pagamentos são de outro usuário: é bug de quem chama.</exception>
    public static Maybe<Pagamento> Obter(Despesa despesa, MesReferencia mesReferencia, PagamentosFaturas pagamentosFaturas)
    {
        pagamentosFaturas.ConferirDono(despesa.IdUsuario, nameof(pagamentosFaturas));

        return ObterPelaFatura(despesa, mesReferencia, pagamentosFaturas).Or(() => despesa.PagamentoDoMes(mesReferencia));
    }

    /// <summary>
    /// O pagamento que a transação pagou ou, sendo compra do cartão, cobrou, como o <see cref="Obter"/> o dá no mês dele;
    /// vazio quando a despesa não usa a transação.
    /// </summary>
    /// <param name="pagamentosFaturas">Todos os pagamentos de fatura do dono da despesa.</param>
    /// <exception cref="ArgumentException">Quando os pagamentos são de outro usuário: é bug de quem chama.</exception>
    public static Maybe<Pagamento> ObterDaTransacao(Despesa despesa, IdTransacao idTransacao, PagamentosFaturas pagamentosFaturas)
    {
        pagamentosFaturas.ConferirDono(despesa.IdUsuario, nameof(pagamentosFaturas));

        return despesa
            .PagamentoCobradoPor(idTransacao)
            .Or(() => despesa.PagamentoRealizadoPor(idTransacao))
            .Bind(pagamento => Obter(despesa, pagamento.MesReferencia, pagamentosFaturas));
    }

    /// <summary>Lê a despesa e os pagamentos de fatura, por isso mora aqui.</summary>
    private static Maybe<Pagamento> ObterPelaFatura(Despesa despesa, MesReferencia mesReferencia, PagamentosFaturas pagamentosFaturas)
    {
        if (despesa is not IDespesaDoCartao despesaCartao)
            return Maybe<Pagamento>.None;

        return pagamentosFaturas
            .ObterDoCartao(despesaCartao.IdCartao, mesReferencia)
            .Bind(p => despesaCartao.ObterPagamentoPelaFatura(p.IdSaida, p.Data, mesReferencia));
    }
}
