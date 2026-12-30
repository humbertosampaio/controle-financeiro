using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Aponta todo par de saída e entrada que pode ser a mesma transferência entre contas do usuário
/// (<see cref="TransacaoConta.PodeSerTransferenciaPropriaPara"/>), sem gravar nada. Ficam de fora a saída que já pagou uma despesa
/// ou uma fatura, a ponta de uma transferência vigente, a transação de uma empresa do usuário, mesmo com o nome dele no texto,
/// e o par que ele desfez, que por isso também não contam no empate. O par empatado é apontado, e o
/// <see cref="CandidatoTransferenciaPropria.EhParUnico"/> diz que ele empata.
/// </summary>
public static class CandidatosTransferenciaPropriaService
{
    /// <param name="transacoesConta">As transações de todas as contas do usuário: sem uma delas, o empate não aparece.</param>
    /// <param name="despesasPagas">As despesas que alguma das saídas já pagou, inteiras ou por uma das parcelas.</param>
    /// <param name="pagamentosFaturas">Todos os pagamentos de fatura do usuário.</param>
    /// <param name="transferencias">Todas as transferências do usuário, vigentes e desfeitas.</param>
    /// <param name="empresasUsuario">Todas as empresas do usuário.</param>
    /// <exception cref="ArgumentException">Quando um item das listas é de outro usuário: é bug de quem chama.</exception>
    public static IReadOnlyList<CandidatoTransferenciaPropria> Apontar(
        Usuario usuario,
        IReadOnlyCollection<TransacaoConta> transacoesConta,
        IReadOnlyCollection<Despesa> despesasPagas,
        PagamentosFaturas pagamentosFaturas,
        TransferenciasProprias transferencias,
        EmpresasUsuario empresasUsuario)
    {
        transacoesConta.ConferirDono(usuario.Id, nameof(transacoesConta));
        despesasPagas.ConferirDono(usuario.Id, nameof(despesasPagas));
        pagamentosFaturas.ConferirDono(usuario.Id, nameof(pagamentosFaturas));
        transferencias.ConferirDono(usuario.Id, nameof(transferencias));
        empresasUsuario.ConferirDono(usuario.Id, nameof(empresasUsuario));

        TransacaoConta[] transacoesLivres = transacoesConta
            .Where(transacao => !UsoTransacaoService.EstaEmUso(transacao, despesasPagas, pagamentosFaturas, transferencias))
            .Where(transacao => ReconhecimentoEmpresaService.Reconhecer(transacao, empresasUsuario).HasNoValue)
            .ToArray();

        (TransacaoConta Saida, TransacaoConta Entrada)[] paresPossiveis = transacoesLivres
            .Where(transacao => transacao.EhSaida)
            .SelectMany(saida => transacoesLivres
                .Where(saida.PodeSerTransferenciaPropriaPara)
                .Select(entrada => (Saida: saida, Entrada: entrada)))
            .Where(par => !transferencias.FoiDesfeita(MontarPar(par.Saida, par.Entrada)))
            .ToArray();

        ParesUnicos<TransacaoConta, TransacaoConta> paresUnicos = new(paresPossiveis);

        return paresPossiveis
            .Select(par => new CandidatoTransferenciaPropria(
                usuario.Id,
                MontarPar(par.Saida, par.Entrada),
                ehParUnico: paresUnicos.Contains(par),
                saidaMencionaUsuario: usuario.EhMencionadoEm(par.Saida.DescricaoEContraparteSemDocumentos),
                entradaMencionaUsuario: usuario.EhMencionadoEm(par.Entrada.DescricaoEContraparteSemDocumentos),
                temMesmaData: par.Saida.Data == par.Entrada.Data))
            .ToArray();
    }

    private static ParTransferenciaPropria MontarPar(TransacaoConta saida, TransacaoConta entrada) =>
        ParTransferenciaPropria.Criar(saida.Id, entrada.Id).Value;
}
