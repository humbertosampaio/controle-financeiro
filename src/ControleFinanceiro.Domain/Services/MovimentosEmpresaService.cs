using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Lista os movimentos das empresas do usuário: as transações da conta que o <see cref="ReconhecimentoEmpresaService"/>
/// reconhece, cada uma com o <see cref="TipoMovimentoEmpresa"/>. A de valor zero fica de fora.
/// </summary>
public static class MovimentosEmpresaService
{
    /// <param name="despesasPagas">As despesas que alguma das transações já pagou, inteiras ou por uma das parcelas.</param>
    /// <param name="pagamentosFaturas">Todos os pagamentos de fatura do usuário.</param>
    /// <param name="transferencias">Todas as transferências do usuário, vigentes e desfeitas.</param>
    /// <returns>Os movimentos na ordem das transações.</returns>
    /// <exception cref="ArgumentException">Quando um item das listas é de outro usuário: é bug de quem chama.</exception>
    public static IReadOnlyList<MovimentoEmpresa> Listar(
        EmpresasUsuario empresasUsuario,
        IReadOnlyCollection<TransacaoConta> transacoesConta,
        IReadOnlyCollection<Despesa> despesasPagas,
        PagamentosFaturas pagamentosFaturas,
        TransferenciasProprias transferencias)
    {
        transacoesConta.ConferirDono(empresasUsuario.IdUsuario, nameof(transacoesConta));
        despesasPagas.ConferirDono(empresasUsuario.IdUsuario, nameof(despesasPagas));
        pagamentosFaturas.ConferirDono(empresasUsuario.IdUsuario, nameof(pagamentosFaturas));
        transferencias.ConferirDono(empresasUsuario.IdUsuario, nameof(transferencias));

        return transacoesConta
            .Where(transacao => transacao.MovimentaDinheiro)
            .Select(transacao => ReconhecimentoEmpresaService
                .Reconhecer(transacao, empresasUsuario)
                .Map(empresa => new MovimentoEmpresa(
                    empresa.Id,
                    transacao.Id,
                    Classificar(empresa, transacao, despesasPagas, pagamentosFaturas, transferencias))))
            .Choose()
            .ToArray();
    }

    private static TipoMovimentoEmpresa Classificar(
        Empresa empresa,
        TransacaoConta transacao,
        IReadOnlyCollection<Despesa> despesasPagas,
        PagamentosFaturas pagamentosFaturas,
        TransferenciasProprias transferencias)
    {
        if (UsoTransacaoService.EstaEmUso(transacao, despesasPagas, pagamentosFaturas, transferencias))
            return TipoMovimentoEmpresa.EmUso;

        if (transacao.EhSaida)
            return TipoMovimentoEmpresa.Aporte;

        return empresa.EhDevolucaoAporte(transacao.Id) ? TipoMovimentoEmpresa.DevolucaoAporte : TipoMovimentoEmpresa.Renda;
    }
}
