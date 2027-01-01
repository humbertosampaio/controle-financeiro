using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Aponta os pares de saída e entrada que podem ser a mesma transferência entre contas do usuário
/// (<see cref="TransacaoConta.PodeSerTransferenciaPropriaPara"/>), sem gravar nada, e diz quais são conclusivos
/// (<see cref="ParesTransferenciaPropriaConclusivos"/>). Ficam de fora a transação em uso ou de uma empresa do usuário, o par em que
/// uma contraparte prova que a outra conta não é aquela, o par com os mesmos dados de um que o usuário desfez e o que
/// disputa uma transação com um conclusivo.
/// </summary>
public static class CandidatosTransferenciaPropriaService
{
    /// <param name="contasUsuario">Todas as contas do usuário, que dizem o banco de cada transação.</param>
    /// <param name="transacoesConta">As transações de todas as contas do usuário: sem uma delas, o empate não aparece.</param>
    /// <param name="despesasPagas">As despesas que alguma das saídas já pagou.</param>
    /// <param name="pagamentosFaturas">Todos os pagamentos de fatura do usuário.</param>
    /// <param name="transferencias">Todas as transferências do usuário, vigentes e desfeitas.</param>
    /// <param name="empresasUsuario">Todas as empresas do usuário.</param>
    /// <exception cref="ArgumentException">Quando um item das listas é de outro usuário: é bug de quem chama.</exception>
    public static IReadOnlyList<CandidatoTransferenciaPropria> Apontar(
        ContasUsuario contasUsuario,
        IReadOnlyCollection<TransacaoConta> transacoesConta,
        IReadOnlyCollection<Despesa> despesasPagas,
        PagamentosFaturas pagamentosFaturas,
        TransferenciasProprias transferencias,
        EmpresasUsuario empresasUsuario)
    {
        IdUsuario idUsuario = contasUsuario.IdUsuario;
        transacoesConta.ConferirDono(idUsuario, nameof(transacoesConta));
        despesasPagas.ConferirDono(idUsuario, nameof(despesasPagas));
        pagamentosFaturas.ConferirDono(idUsuario, nameof(pagamentosFaturas));
        transferencias.ConferirDono(idUsuario, nameof(transferencias));
        empresasUsuario.ConferirDono(idUsuario, nameof(empresasUsuario));

        TransacaoConta[] transacoesLivres = transacoesConta
            .Where(transacao => !UsoTransacaoService.EstaEmUso(transacao, despesasPagas, pagamentosFaturas, transferencias))
            .Where(transacao => ReconhecimentoEmpresaService.Reconhecer(transacao, empresasUsuario).HasNoValue)
            .ToArray();
        ParPossivelTransferenciaPropria[] paresDesfeitos = ListarParesDesfeitos(transferencias, transacoesConta, contasUsuario);

        ParPossivelTransferenciaPropria[] paresPossiveis = transacoesLivres
            .Where(transacao => transacao.EhSaida)
            .SelectMany(saida => transacoesLivres
                .Where(saida.PodeSerTransferenciaPropriaPara)
                .Select(entrada => MontarPar(saida, entrada, contasUsuario)))
            .Where(par => !par.Prova.EhContraditoria)
            .ToArray();
        ParesTransferenciaPropriaConclusivos paresConclusivos = new(paresPossiveis, paresDesfeitos);

        return MontarCandidatos(
            idUsuario,
            paresPossiveis
                .Where(par => !par.TemMesmosDadosQueAlgum(paresDesfeitos))
                .Where(par => !paresConclusivos.DisputaTransacaoCom(par))
                .ToArray(),
            paresConclusivos);
    }

    private static ParPossivelTransferenciaPropria[] ListarParesDesfeitos(
        TransferenciasProprias transferencias,
        IReadOnlyCollection<TransacaoConta> transacoesConta,
        ContasUsuario contasUsuario)
    {
        Dictionary<IdTransacao, TransacaoConta> transacoesPorId = transacoesConta.ToDictionary(transacao => transacao.Id);

        return transferencias.Desfeitas
            .Select(desfeita => MontarPar(transacoesPorId[desfeita.IdSaida], transacoesPorId[desfeita.IdEntrada], contasUsuario))
            .ToArray();
    }

    /// <summary>A contraparte de cada transação é conferida com o banco da conta da outra.</summary>
    private static ParPossivelTransferenciaPropria MontarPar(TransacaoConta saida, TransacaoConta entrada, ContasUsuario contasUsuario)
    {
        ProvaTransferenciaPropria prova = new(
            saida.Contraparte.ObterEvidenciaContaPropria(contasUsuario[entrada.IdConta].Banco),
            entrada.Contraparte.ObterEvidenciaContaPropria(contasUsuario[saida.IdConta].Banco));

        return new ParPossivelTransferenciaPropria(saida, entrada, prova);
    }

    private static CandidatoTransferenciaPropria[] MontarCandidatos(
        IdUsuario idUsuario,
        ParPossivelTransferenciaPropria[] pares,
        ParesTransferenciaPropriaConclusivos paresConclusivos)
    {
        ParesUnicos<TransacaoConta, TransacaoConta> paresUnicos = new(pares.Select(par => (par.Saida, par.Entrada)));

        return pares
            .Select(par => new CandidatoTransferenciaPropria(
                idUsuario,
                par.ObterParTransferenciaPropria(),
                ehConclusivo: paresConclusivos.Contains(par),
                ehParUnico: paresUnicos.Contains((par.Saida, par.Entrada)),
                par.Prova,
                par.TemMesmaData))
            .ToArray();
    }
}
