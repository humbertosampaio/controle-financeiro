using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Vincula uma saída a uma despesa sem perguntar ao usuário, e o registra na despesa. A confiança é declarada pelo agente,
/// então o vínculo passa antes por uma trava objetiva: o texto da saída identifica o beneficiário da despesa, ela aguarda
/// vínculo no <see cref="Transacao.MesDespesa"/> da saída, e as duas formam um par único nesse mês. O valor diferente do
/// projetado não bloqueia, porque a despesa fixa varia.
/// </summary>
public static class VinculoAutomaticoService
{
    /// <summary>
    /// Vincula pela regra do <see cref="VinculoTransacaoService.Vincular"/>, sem refazer o vínculo que o usuário desfez. Na
    /// falha, nada muda.
    /// </summary>
    /// <param name="beneficiario">O beneficiário da despesa.</param>
    /// <param name="saidasLivresMes">
    /// As saídas que podem pagar ou cobrar uma despesa (<see cref="ConferenciaSaidaService.PodePagarOuCobrarDespesa"/>) e que
    /// nenhuma despesa nem pagamento de fatura usa, com o mesmo <see cref="Transacao.MesDespesa"/> da transação, com ou sem
    /// ela.
    /// </param>
    /// <param name="despesasPendentesMes">
    /// As despesas que aguardam vínculo no <see cref="Transacao.MesDespesa"/> da transação, com ou sem a própria despesa.
    /// </param>
    /// <param name="despesaQueUsaATransacao">A despesa que já usa a transação, se houver.</param>
    /// <param name="pagamentosFaturas">Todos os pagamentos de fatura do usuário.</param>
    /// <param name="transferenciasProprias">Todas as transferências próprias do usuário, vigentes e desfeitas.</param>
    /// <param name="empresasUsuario">Todas as empresas do usuário.</param>
    /// <param name="cartoesDoUsuario">Todos os cartões do usuário.</param>
    /// <param name="vinculoAutomatico">O registro deste vínculo, com a mesma transação.</param>
    /// <exception cref="ArgumentException">
    /// Quando algum item é de outro usuário, o beneficiário não é o da despesa ou o registro é de outra transação: é bug de
    /// quem chama.
    /// </exception>
    public static UnitResult<Erro> Vincular(
        Transacao transacao,
        Despesa despesa,
        Beneficiario beneficiario,
        IReadOnlyCollection<Transacao> saidasLivresMes,
        IReadOnlyCollection<Despesa> despesasPendentesMes,
        Maybe<Despesa> despesaQueUsaATransacao,
        PagamentosFaturas pagamentosFaturas,
        TransferenciasProprias transferenciasProprias,
        EmpresasUsuario empresasUsuario,
        CartoesUsuario cartoesDoUsuario,
        VinculoAutomatico vinculoAutomatico)
    {
        transacao.ConferirDono(despesa.IdUsuario, nameof(transacao));
        saidasLivresMes.ConferirDono(despesa.IdUsuario, nameof(saidasLivresMes));
        despesasPendentesMes.ConferirDono(despesa.IdUsuario, nameof(despesasPendentesMes));

        if (beneficiario.Id != despesa.IdBeneficiario)
            throw new ArgumentException("O beneficiário não é o da despesa.", nameof(beneficiario));

        if (vinculoAutomatico.IdTransacao != transacao.Id)
            throw new ArgumentException("O registro é de outra transação.", nameof(vinculoAutomatico));

        if (!beneficiario.PossuiAlias(transacao.AliasTextoBeneficiario))
            return ErroBeneficiarioNaoIdentificado.Instancia;

        if (!despesa.AguardaVinculo(transacao.MesDespesa))
            return ErroDespesaNaoAguardaVinculo.Instancia;

        bool temOutraSaida = saidasLivresMes.Any(s => s != transacao && beneficiario.PossuiAlias(s.AliasTextoBeneficiario));
        bool temOutraDespesa = despesasPendentesMes.Any(d => d != despesa && d.IdBeneficiario == beneficiario.Id);
        if (temOutraSaida || temOutraDespesa)
            return ErroVinculoAmbiguo.Instancia;

        return VinculoTransacaoService
            .Vincular(
                transacao,
                despesa,
                despesaQueUsaATransacao,
                pagamentosFaturas,
                transferenciasProprias,
                empresasUsuario,
                cartoesDoUsuario,
                refazerVinculoDesfeito: false)
            .Tap(() => despesa.RegistrarVinculoAutomatico(vinculoAutomatico));
    }
}
