using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.PagamentosFatura;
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
    /// <param name="despesasPagas">As despesas que a transação pode ter pagado, inteiras ou por uma das parcelas.</param>
    /// <param name="pagamentosFaturas">Todos os pagamentos de fatura do usuário.</param>
    /// <param name="transferencias">Todas as transferências do usuário, vigentes e desfeitas.</param>
    public static bool EstaEmUso(
        TransacaoConta transacao,
        IEnumerable<Despesa> despesasPagas,
        PagamentosFaturas pagamentosFaturas,
        TransferenciasProprias transferencias)
    {
        return transferencias.UsaTransacao(transacao.Id)
            || pagamentosFaturas.UsaTransacao(transacao.Id)
            || despesasPagas.Any(despesa => despesa.UsaTransacao(transacao.Id));
    }
}
