using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Confere se uma transação é uma saída que pode pagar ou cobrar despesa, a mesma regra para quem vincula e para as
/// listagens que só trazem o que pode ser despesa, e se ela foi para um terceiro, a parte dessa regra que não olha se a
/// saída já pagou uma fatura.
/// </summary>
public static class ConferenciaSaidaService
{
    /// <summary>
    /// Se a transação é uma saída que pode pagar ou cobrar uma despesa, já vinculada a uma ou não: a que pagou uma fatura, a
    /// transferência própria vigente e o aporte numa empresa do usuário não podem.
    /// </summary>
    /// <param name="pagamentosFaturas">Todos os pagamentos de fatura do usuário.</param>
    /// <param name="transferenciasProprias">Todas as transferências próprias do usuário, vigentes e desfeitas.</param>
    /// <param name="empresasUsuario">Todas as empresas do usuário.</param>
    /// <exception cref="ArgumentException">
    /// Quando os pagamentos de fatura, as transferências ou as empresas são de outro usuário: é bug de quem chama.
    /// </exception>
    public static bool PodePagarOuCobrarDespesa(
        Transacao transacao,
        PagamentosFaturas pagamentosFaturas,
        TransferenciasProprias transferenciasProprias,
        EmpresasUsuario empresasUsuario)
    {
        pagamentosFaturas.ConferirDono(transacao.IdUsuario, nameof(pagamentosFaturas));
        transferenciasProprias.ConferirDono(transacao.IdUsuario, nameof(transferenciasProprias));
        empresasUsuario.ConferirDono(transacao.IdUsuario, nameof(empresasUsuario));

        return ConferirPodePagarOuCobrarDespesa(transacao, pagamentosFaturas, transferenciasProprias, empresasUsuario).IsSuccess;
    }

    /// <summary>
    /// A <see cref="PodePagarOuCobrarDespesa"/> com o motivo da recusa. Interno para o
    /// <see cref="VinculoTransacaoService"/>, que já conferiu o usuário.
    /// </summary>
    internal static UnitResult<Erro> ConferirPodePagarOuCobrarDespesa(
        Transacao transacao,
        PagamentosFaturas pagamentosFaturas,
        TransferenciasProprias transferenciasProprias,
        EmpresasUsuario empresasUsuario)
    {
        Maybe<PagamentoFatura> pagamentoFatura = pagamentosFaturas.ObterDaSaida(transacao.Id);
        if (pagamentoFatura.HasValue)
            return new ErroTransacaoPagouFatura(pagamentoFatura.Value.Id);

        return ConferirSaidaParaTerceiro(transacao, transferenciasProprias, empresasUsuario);
    }

    /// <summary>
    /// Se a transação é uma saída que foi para um terceiro, com o motivo da recusa: na transferência própria vigente quem a
    /// recebeu foi o próprio usuário, e no aporte, uma empresa dele. Não olha se ela já pagou uma fatura: para saber se
    /// ela pode ser despesa, use a <see cref="PodePagarOuCobrarDespesa"/>. Interno porque quem o chama já conferiu o usuário.
    /// </summary>
    internal static UnitResult<Erro> ConferirSaidaParaTerceiro(
        Transacao transacao,
        TransferenciasProprias transferenciasProprias,
        EmpresasUsuario empresasUsuario)
    {
        if (!transacao.EhSaida)
            return ErroTransacaoNaoEhSaida.Instancia;

        Maybe<TransferenciaPropria> transferenciaVigente = transferenciasProprias.ObterDaTransacao(transacao.Id);
        if (transferenciaVigente.HasValue)
            return new ErroTransacaoEmTransferenciaPropria(transferenciaVigente.Value.Id);

        Maybe<Empresa> empresaAporte = ReconhecimentoEmpresaService.ReconhecerAporte(transacao, empresasUsuario);
        if (empresaAporte.HasValue)
            return new ErroTransacaoEhAporte(empresaAporte.Value.Id, empresaAporte.Value.RazaoSocial);

        return UnitResult.Success<Erro>();
    }
}
