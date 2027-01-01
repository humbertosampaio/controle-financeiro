using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Refaz a transferência própria que o usuário desfez, quando nenhuma das duas transações ganhou outro uso depois disso.
/// </summary>
public static class TransferenciaPropriaService
{
    /// <summary>
    /// Refaz a transferência desfeita, a pedido do usuário; a vigente fica como está. Falha com o uso que impede:
    /// <see cref="ErroTransacaoJaVinculada"/>, <see cref="ErroTransacaoPagouFatura"/> ou
    /// <see cref="ErroTransacaoEmTransferenciaPropria"/>, primeiro o da saída. A transação reconhecida numa empresa do usuário
    /// não impede: a transferência vigente prevalece sobre o reconhecimento.
    /// </summary>
    /// <param name="transferencia">Uma das <paramref name="transferencias"/>.</param>
    /// <param name="despesasPagas">As despesas que a saída ou a entrada já pagou.</param>
    /// <param name="pagamentosFaturas">Todos os pagamentos de fatura do usuário.</param>
    /// <param name="transferencias">Todas as transferências do usuário, vigentes e desfeitas.</param>
    /// <exception cref="ArgumentException">
    /// Quando as despesas, os pagamentos de fatura ou as transferências são de outro usuário, ou quando a transferência
    /// desfeita não está na coleção: é bug de quem chama.
    /// </exception>
    public static UnitResult<Erro> Refazer(
        TransferenciaPropria transferencia,
        IReadOnlyCollection<Despesa> despesasPagas,
        PagamentosFaturas pagamentosFaturas,
        TransferenciasProprias transferencias)
    {
        despesasPagas.ConferirDono(transferencia.IdUsuario, nameof(despesasPagas));
        pagamentosFaturas.ConferirDono(transferencia.IdUsuario, nameof(pagamentosFaturas));
        transferencias.ConferirDono(transferencia.IdUsuario, nameof(transferencias));

        if (transferencia.EhVigente)
            return UnitResult.Success<Erro>();

        return UsoTransacaoService
            .ConferirSemUso(transferencia.IdSaida, despesasPagas, pagamentosFaturas, transferencias)
            .Bind(() => UsoTransacaoService.ConferirSemUso(transferencia.IdEntrada, despesasPagas, pagamentosFaturas, transferencias))
            .Tap(() => transferencias.Refazer(transferencia));
    }
}
