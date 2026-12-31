using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Paga a fatura do cartão com uma saída da conta. A transação e os cartões são apenas lidos. Só a escolha da saída é
/// explícita: se ela é mesmo o pagamento da fatura cabe a quem a escolhe, então valor e data não bloqueiam. Uma saída paga a
/// fatura inteira, e outra saída é recusada. A saída que já paga uma despesa, a que está numa transferência própria e o
/// aporte numa empresa do usuário não pagam fatura, e também são recusados.
/// </summary>
public static class PagamentoFaturaService
{
    /// <summary>
    /// Registra que a saída pagou a fatura inteira, em <paramref name="pagamentosFaturas"/>. As despesas não mudam: a
    /// cobrada passa a sair paga na leitura do mês, também a que for cobrada depois. Repetir com a mesma saída inclui os
    /// cartões que entraram na fatura e não muda nada quando não há o que incluir.
    /// </summary>
    /// <param name="saida">A saída da conta que pagou a fatura.</param>
    /// <param name="fatura">A fatura paga, com todos os cartões do usuário que saem nela.</param>
    /// <param name="importacoesFaturasMes">As importações de fatura do usuário que vencem no mês dela, de qualquer cartão.</param>
    /// <param name="despesaQueUsaATransacao">A despesa que a saída já pagou, se houver.</param>
    /// <param name="pagamentosFaturas">Todos os pagamentos de fatura do usuário.</param>
    /// <param name="transferenciasProprias">Todas as transferências próprias do usuário, vigentes e desfeitas.</param>
    /// <param name="empresasUsuario">Todas as empresas do usuário.</param>
    /// <returns>
    /// O pagamento da saída, novo ou já existente. O novo fica em <see cref="PagamentosFaturas.Criados"/>, para quem chama
    /// gravar.
    /// </returns>
    /// <remarks>
    /// A fatura não diz de quem é. A de outro usuário falha com <see cref="ErroFaturaNaoImportada"/>, porque as importações
    /// são conferidas como do dono da saída e uma delas precisa ser de um cartão da fatura.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// Quando um dos demais argumentos é de um usuário diferente do dono da saída: é bug de quem chama.
    /// </exception>
    public static Result<PagamentoFatura, Erro> Pagar(
        Transacao saida,
        FaturaCartao fatura,
        IReadOnlyCollection<ImportacaoFatura> importacoesFaturasMes,
        Maybe<Despesa> despesaQueUsaATransacao,
        PagamentosFaturas pagamentosFaturas,
        TransferenciasProprias transferenciasProprias,
        EmpresasUsuario empresasUsuario)
    {
        importacoesFaturasMes.ConferirDono(saida.IdUsuario, nameof(importacoesFaturasMes));

        if (despesaQueUsaATransacao.HasValue)
            despesaQueUsaATransacao.Value.ConferirDono(saida.IdUsuario, nameof(despesaQueUsaATransacao));

        pagamentosFaturas.ConferirDono(saida.IdUsuario, nameof(pagamentosFaturas));
        transferenciasProprias.ConferirDono(saida.IdUsuario, nameof(transferenciasProprias));
        empresasUsuario.ConferirDono(saida.IdUsuario, nameof(empresasUsuario));

        if (despesaQueUsaATransacao.HasValue)
            return new ErroTransacaoJaVinculada(despesaQueUsaATransacao.Value.Id);

        // O Registrar repete esta conferência; aqui ela vem antes das outras porque o pagamento já gravado vale primeiro.
        UnitResult<Erro> conferenciaOutraFatura = pagamentosFaturas.ConferirOutraFatura(saida.Id, fatura);
        if (conferenciaOutraFatura.IsFailure)
            return conferenciaOutraFatura.Error;

        UnitResult<Erro> conferenciaSaida = ConferenciaSaidaService.ConferirPodePagarOuCobrarDespesa(saida, transferenciasProprias, empresasUsuario);
        if (conferenciaSaida.IsFailure)
            return conferenciaSaida.Error;

        if (saida is not TransacaoConta)
            return ErroOrigemIncompativelComDespesa.Instancia;

        if (!fatura.FoiImportadaNoMes(importacoesFaturasMes))
            return ErroFaturaNaoImportada.Instancia;

        return pagamentosFaturas.Registrar(saida.Id, saida.Data, fatura);
    }
}
