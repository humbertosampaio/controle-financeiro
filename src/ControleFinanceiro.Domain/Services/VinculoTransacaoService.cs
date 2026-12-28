using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Liga uma saída a uma despesa e desfaz essa ligação. A saída da conta paga a despesa simples, e a compra do cartão
/// cobra a despesa adiada ou uma parcela, sem pagá-la. Só a despesa muda, e a transação é apenas lida. Uma saída é usada
/// por no máximo uma despesa: o serviço recusa a transação já usada, e os índices únicos são a rede para duas requisições
/// ao mesmo tempo. A saída que está numa transferência própria e o aporte numa empresa do usuário não são despesa, e
/// também são recusados. Se a transação é mesmo a certa cabe a quem vincula, então beneficiário, janela de data e
/// proximidade de valor não bloqueiam.
/// </summary>
public static class VinculoTransacaoService
{
    /// <param name="despesaQueUsaATransacao">
    /// A despesa que já usa a transação, se houver: a que ela cobrou, quando é do cartão, ou uma que ela pagou, quando é da
    /// conta.
    /// </param>
    /// <param name="transferenciasProprias">Todas as transferências próprias do usuário, vigentes e desfeitas.</param>
    /// <param name="empresasUsuario">Todas as empresas do usuário.</param>
    /// <param name="cartoesDoUsuario">
    /// Todos os cartões do usuário, entre eles o da despesa adiada: a compra de outro cartão da mesma fatura também a cobra.
    /// </param>
    /// <param name="refazerVinculoDesfeito">
    /// Se o vínculo que o usuário desfez pode ser refeito. Só passa verdadeiro quem vincula a pedido dele e a avaliação do
    /// agente, que ignora os vínculos desfeitos e nunca grava; senão, esse vínculo falha com <see cref="ErroVinculoDesfeito"/>.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Quando a transação, a despesa que a usa, as transferências, as empresas ou um cartão é de outro usuário, ou quando o
    /// cartão da despesa adiada não está na lista: é bug de quem chama.
    /// </exception>
    /// <exception cref="InvalidOperationException">Quando o tipo da despesa não tem regra de vínculo.</exception>
    public static Result<VinculoTransacao, Erro> Vincular(
        Transacao transacao,
        Despesa despesa,
        Maybe<Despesa> despesaQueUsaATransacao,
        TransferenciasProprias transferenciasProprias,
        EmpresasUsuario empresasUsuario,
        CartoesUsuario cartoesDoUsuario,
        bool refazerVinculoDesfeito)
    {
        transacao.ConferirDono(despesa.IdUsuario, nameof(transacao));

        if (despesaQueUsaATransacao.HasValue)
            despesaQueUsaATransacao.Value.ConferirDono(despesa.IdUsuario, nameof(despesaQueUsaATransacao));

        transferenciasProprias.ConferirDono(despesa.IdUsuario, nameof(transferenciasProprias));
        empresasUsuario.ConferirDono(despesa.IdUsuario, nameof(empresasUsuario));
        cartoesDoUsuario.ConferirDono(despesa.IdUsuario, nameof(cartoesDoUsuario));

        if (despesaQueUsaATransacao.HasValue)
            return new ErroTransacaoJaVinculada(despesaQueUsaATransacao.Value.Id);

        UnitResult<Erro> conferencia = ConferirPodeSerDespesa(transacao, transferenciasProprias, empresasUsuario);
        if (conferencia.IsFailure)
            return conferencia.Error;

        return despesa switch
        {
            DespesaSimples simples => VincularSimples(transacao, simples, refazerVinculoDesfeito),
            DespesaAdiada adiada => VincularAdiada(transacao, adiada, cartoesDoUsuario, refazerVinculoDesfeito),
            DespesaParcelada parcelada => VincularParcelada(transacao, parcelada, refazerVinculoDesfeito),
            _ => throw new InvalidOperationException($"Despesa sem regra de vínculo: {despesa.GetType().Name}"),
        };
    }

    /// <summary>
    /// Se a transação é uma saída que pode ser despesa, já ligada a uma ou não: a transferência própria vigente e o aporte
    /// numa empresa do usuário não podem.
    /// </summary>
    /// <param name="transferenciasProprias">Todas as transferências próprias do usuário, vigentes e desfeitas.</param>
    /// <param name="empresasUsuario">Todas as empresas do usuário.</param>
    /// <exception cref="ArgumentException">Quando as transferências ou as empresas são de outro usuário: é bug de quem chama.</exception>
    public static bool PodeSerDespesa(Transacao transacao, TransferenciasProprias transferenciasProprias, EmpresasUsuario empresasUsuario)
    {
        transferenciasProprias.ConferirDono(transacao.IdUsuario, nameof(transferenciasProprias));
        empresasUsuario.ConferirDono(transacao.IdUsuario, nameof(empresasUsuario));

        return ConferirPodeSerDespesa(transacao, transferenciasProprias, empresasUsuario).IsSuccess;
    }

    private static UnitResult<Erro> ConferirPodeSerDespesa(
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

    /// <summary>Só a saída da conta paga a simples. A parcela do cartão falha pela parcela, e a compra à vista, pela origem.</summary>
    private static Result<VinculoTransacao, Erro> VincularSimples(Transacao transacao, DespesaSimples simples, bool refazerVinculoDesfeito)
    {
        return transacao switch
        {
            TransacaoConta saidaConta => simples.PagarCom(saidaConta.Id, saidaConta.Data, saidaConta.ValorAbsoluto, refazerVinculoDesfeito),
            TransacaoCartao { EhParcelada: true } => ErroParcelaIncompativelComDespesa.Instancia,
            TransacaoCartao => ErroOrigemIncompativelComDespesa.Instancia,
            _ => throw TransacaoSemRegra(transacao),
        };
    }

    private static Result<VinculoTransacao, Erro> VincularAdiada(
        Transacao transacao,
        DespesaAdiada adiada,
        CartoesUsuario cartoesDoUsuario,
        bool refazerVinculoDesfeito)
    {
        return transacao switch
        {
            TransacaoCartao compra => VincularAdiada(compra, adiada, cartoesDoUsuario, refazerVinculoDesfeito),
            TransacaoConta => ErroOrigemIncompativelComDespesa.Instancia,
            _ => throw TransacaoSemRegra(transacao),
        };
    }

    /// <remarks>A compra de qualquer cartão da fatura em que a despesa vence a cobra, como os finais do C6.</remarks>
    private static Result<VinculoTransacao, Erro> VincularAdiada(
        TransacaoCartao compra,
        DespesaAdiada adiada,
        CartoesUsuario cartoesDoUsuario,
        bool refazerVinculoDesfeito)
    {
        if (compra.EhParcelada)
            return ErroParcelaIncompativelComDespesa.Instancia;

        FaturaCartao fatura = FaturaCartao.DoCartao(adiada.IdCartao, cartoesDoUsuario, adiada.MesReferencia);

        if (!fatura.Contem(compra.IdCartao))
            return ErroOrigemIncompativelComDespesa.Instancia;

        return adiada.CobrarCom(new Cobranca(compra.Id, compra.ValorAbsoluto), refazerVinculoDesfeito);
    }

    /// <summary>Só a parcela do cartão cobra a parcelada: a saída da conta não traz parcela.</summary>
    private static Result<VinculoTransacao, Erro> VincularParcelada(Transacao transacao, DespesaParcelada parcelada, bool refazerVinculoDesfeito)
    {
        return transacao switch
        {
            TransacaoCartao compra => VincularParcelada(compra, parcelada, refazerVinculoDesfeito),
            TransacaoConta => ErroParcelaIncompativelComDespesa.Instancia,
            _ => throw TransacaoSemRegra(transacao),
        };
    }

    /// <remarks>
    /// O mês da parcela não entra na conferência, para um fechamento deslocado por feriado não impedir o vínculo. A chave
    /// da compra leva o beneficiário da própria despesa, porque o beneficiário não bloqueia o vínculo: a conferência é de
    /// cartão, data, total e número, e a parcela de texto ainda sem alias pode ser ligada à mão. Interno para a
    /// <see cref="ConciliacaoParcelasService"/>, que já conferiu o usuário, a saída e a transação livre.
    /// </remarks>
    internal static Result<VinculoTransacao, Erro> VincularParcelada(TransacaoCartao compra, DespesaParcelada parcelada, bool refazerVinculoDesfeito)
    {
        if (compra.Parcela is not Parcela parcela)
            return ErroParcelaIncompativelComDespesa.Instancia;

        if (compra.IdCartao != parcelada.IdCartao)
            return ErroOrigemIncompativelComDespesa.Instancia;

        if (!parcelada.EhDaCompra(ChaveCompraParcelada.DaTransacao(compra, parcelada.IdBeneficiario)))
            return ErroParcelaIncompativelComDespesa.Instancia;

        return parcelada.CobrarParcela(parcela, new Cobranca(compra.Id, compra.ValorAbsoluto), refazerVinculoDesfeito);
    }

    /// <summary>
    /// Desfaz o que a transação fez na despesa, pela origem dela: a compra do cartão perde a cobrança, e a saída da conta
    /// deixa de pagar. É a mesma regra das buscas <see cref="Despesa.PagamentoCobradoPor"/> e
    /// <see cref="Despesa.PagamentosRealizadosPor"/>. A despesa registra o vínculo como desfeito.
    /// </summary>
    /// <remarks>Por enquanto, só a simples é paga por uma saída da conta.</remarks>
    /// <exception cref="ArgumentException">Quando a transação é de outro usuário: é bug de quem chama.</exception>
    public static UnitResult<Erro> DesfazerVinculo(Transacao transacao, Despesa despesa)
    {
        transacao.ConferirDono(despesa.IdUsuario, nameof(transacao));

        return transacao switch
        {
            TransacaoConta when despesa is not DespesaSimples => ErroTransacaoNaoPagouADespesa.Instancia,
            TransacaoCartao when despesa is DespesaSimples => ErroTransacaoNaoCobrouADespesa.Instancia,
            TransacaoConta or TransacaoCartao => despesa.DesfazerVinculo(transacao.Id),
            _ => throw TransacaoSemRegra(transacao),
        };
    }

    /// <summary>A exceção da filha de <see cref="Transacao"/> sem regra de vínculo, que é bug.</summary>
    internal static InvalidOperationException TransacaoSemRegra(Transacao transacao) =>
        new($"Transação sem regra de vínculo: {transacao.GetType().Name}");
}
