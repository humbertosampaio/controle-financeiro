using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Diz se uma transação da conta já tem um uso gravado, que vale até o usuário o desfazer. Interno porque os serviços que o
/// chamam já conferiram o usuário.
/// </summary>
internal static class UsoTransacaoService
{
    /// <summary>Verdadeiro quando a transação já pagou uma despesa ou uma fatura, ou está numa transferência própria vigente.</summary>
    /// <param name="despesasPagas">As despesas que a transação pode ter pagado.</param>
    /// <param name="pagamentosFaturas">Todos os pagamentos de fatura do usuário.</param>
    /// <param name="transferencias">Todas as transferências do usuário, vigentes e desfeitas.</param>
    public static bool EstaEmUso(
        TransacaoConta transacao,
        IEnumerable<Despesa> despesasPagas,
        PagamentosFaturas pagamentosFaturas,
        TransferenciasProprias transferencias)
    {
        return ConferirSemUso(transacao.Id, despesasPagas, pagamentosFaturas, transferencias).IsFailure;
    }

    /// <summary>
    /// O contrário do <see cref="EstaEmUso"/>, com o uso que impede: falha com <see cref="ErroTransacaoJaVinculada"/>,
    /// <see cref="ErroTransacaoPagouFatura"/> ou <see cref="ErroTransacaoEmTransferenciaPropria"/>.
    /// </summary>
    /// <param name="idTransacao">O id de uma transação da conta.</param>
    /// <param name="despesasPagas">As despesas que a transação pode ter pagado.</param>
    /// <param name="pagamentosFaturas">Todos os pagamentos de fatura do usuário.</param>
    /// <param name="transferencias">Todas as transferências do usuário, vigentes e desfeitas.</param>
    public static UnitResult<Erro> ConferirSemUso(
        IdTransacao idTransacao,
        IEnumerable<Despesa> despesasPagas,
        PagamentosFaturas pagamentosFaturas,
        TransferenciasProprias transferencias)
    {
        Maybe<Despesa> despesaPaga = despesasPagas.TryFirst(despesa => despesa.UsaTransacao(idTransacao));
        if (despesaPaga.HasValue)
            return new ErroTransacaoJaVinculada(despesaPaga.Value.Id);

        return pagamentosFaturas
            .ConferirTransacaoSemUso(idTransacao)
            .Bind(() => transferencias.ConferirTransacaoSemUso(idTransacao));
    }
}
