using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Confere se uma transação é uma saída que pode pagar ou cobrar despesa. É a mesma regra para quem vincula, para quem paga a
/// fatura e para as listagens que só trazem o que pode ser despesa.
/// </summary>
public static class ConferenciaSaidaService
{
    /// <summary>
    /// Se a transação é uma saída que pode pagar ou cobrar uma despesa, já vinculada a uma ou não: a transferência própria
    /// vigente e o aporte numa empresa do usuário não podem.
    /// </summary>
    /// <param name="transferenciasProprias">Todas as transferências próprias do usuário, vigentes e desfeitas.</param>
    /// <param name="empresasUsuario">Todas as empresas do usuário.</param>
    /// <exception cref="ArgumentException">Quando as transferências ou as empresas são de outro usuário: é bug de quem chama.</exception>
    public static bool PodePagarOuCobrarDespesa(Transacao transacao, TransferenciasProprias transferenciasProprias, EmpresasUsuario empresasUsuario)
    {
        transferenciasProprias.ConferirDono(transacao.IdUsuario, nameof(transferenciasProprias));
        empresasUsuario.ConferirDono(transacao.IdUsuario, nameof(empresasUsuario));

        return ConferirSaidaParaTerceiro(transacao, transferenciasProprias, empresasUsuario).IsSuccess;
    }

    /// <summary>
    /// Se a transação é uma saída que foi para um terceiro, com o motivo da recusa: na transferência própria vigente quem a
    /// recebeu foi o próprio usuário, e no aporte, uma empresa dele. Interno porque quem o chama já conferiu o usuário.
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
