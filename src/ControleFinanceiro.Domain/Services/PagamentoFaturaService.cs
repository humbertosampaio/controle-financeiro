using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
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

    /// <summary>
    /// Paga as despesas cobradas e pendentes dos cartões da fatura, no mês de vencimento, com a data da saída e o valor
    /// cobrado. Não registra o <see cref="PagamentoFatura"/>, e cada despesa muda sozinha.
    /// </summary>
    /// <param name="saida">A saída da conta que pagou a fatura.</param>
    /// <param name="cartao">Um dos cartões da fatura; os demais saem dos cartões do usuário.</param>
    /// <param name="mesVencimento">O mês em que a fatura vence.</param>
    /// <param name="cartoesDoUsuario">Todos os cartões do usuário, e só os dele.</param>
    /// <param name="despesasDoMes">As despesas do usuário com pagamento no mês de vencimento, e só as dele.</param>
    /// <param name="despesasPagasPelaSaida">As despesas que a saída já pagou, inteiras ou por uma das parcelas.</param>
    /// <param name="transferenciasProprias">Todas as transferências próprias do usuário, vigentes e desfeitas.</param>
    /// <param name="empresasUsuario">Todas as empresas do usuário.</param>
    /// <exception cref="ArgumentException">
    /// Quando a saída, o cartão, as transferências, as empresas ou um item das listas é de outro usuário: é bug de quem
    /// chama.
    /// </exception>
    public static Result<DespesasPagasFatura, Erro> Pagar(
        Transacao saida,
        Cartao cartao,
        MesReferencia mesVencimento,
        CartoesUsuario cartoesDoUsuario,
        IReadOnlyCollection<Despesa> despesasDoMes,
        IReadOnlyCollection<Despesa> despesasPagasPelaSaida,
        TransferenciasProprias transferenciasProprias,
        EmpresasUsuario empresasUsuario)
    {
        ConferirUsuario(saida, cartao, cartoesDoUsuario, despesasDoMes, despesasPagasPelaSaida, transferenciasProprias, empresasUsuario);

        if (despesasPagasPelaSaida.OfType<DespesaSimples>().FirstOrDefault() is DespesaSimples simples)
            return new ErroTransacaoJaVinculada(simples.Id);

        FaturaCartao fatura = FaturaCartao.DoCartao(cartao.Id, cartoesDoUsuario, mesVencimento);

        if (despesasPagasPelaSaida.Any(d => d is not IDespesaDoCartao doCartao || !doCartao.FoiPagaApenasPelaFatura(fatura, saida.Id)))
            return ErroTransacaoPagaOutraFatura.Instancia;

        UnitResult<Erro> conferencia = ConferenciaSaidaService.ConferirPodePagarOuCobrarDespesa(saida, transferenciasProprias, empresasUsuario);
        if (conferencia.IsFailure)
            return conferencia.Error;

        if (saida is not TransacaoConta)
            return ErroOrigemIncompativelComDespesa.Instancia;

        if (SaidaPagamentoFatura(fatura, despesasDoMes).Where(id => id != saida.Id).HasValue)
            return ErroFaturaPagaPorOutraSaida.Instancia;

        List<Despesa> pagas = [];
        foreach (Despesa despesa in despesasDoMes)
        {
            if (despesa is IDespesaDoCartao doCartao && doCartao.PagarFatura(fatura, saida.Id, saida.Data))
                pagas.Add(despesa);
        }

        return pagas.Count > 0
            ? new DespesasPagasFatura(pagas, mesVencimento)
            : ErroFaturaSemCobrancaPendente.Instancia;
    }

    /// <summary>
    /// A saída que pagou despesas da <paramref name="fatura"/>, a única, porque pagar com outra é recusado.
    /// Pagar de novo com ela paga as cobranças que chegaram depois.
    /// </summary>
    /// <param name="despesasMes">As despesas com pagamento no mês de vencimento da fatura.</param>
    public static Maybe<IdTransacao> SaidaPagamentoFatura(FaturaCartao fatura, IEnumerable<Despesa> despesasMes)
    {
        return despesasMes
            .OfType<IDespesaDoCartao>()
            .Select(d => d.SaidaPagamentoFatura(fatura))
            .Choose()
            .TryFirst();
    }

    /// <summary>
    /// Desfaz o pagamento da fatura pela saída: as despesas do cartão e as parcelas que ela pagou voltam a pendente, com a
    /// cobrança preservada. Cada despesa muda sozinha. A simples paga pela mesma saída fica como está, porque se desfaz
    /// pelo <see cref="VinculoTransacaoService.DesfazerVinculo"/>. Na falha, as despesas desfeitas antes da que falhou ficam
    /// alteradas, e quem chama não grava.
    /// </summary>
    /// <param name="saida">A saída da conta que pagou a fatura.</param>
    /// <param name="despesasPagasPelaSaida">
    /// As despesas que a saída pagou, inteiras ou por uma das parcelas. Sem nenhuma do cartão, a saída não pagou fatura, e
    /// a chamada falha com <see cref="ErroTransacaoNaoPagouADespesa"/>.
    /// </param>
    /// <exception cref="ArgumentException">Quando uma despesa da lista é de outro usuário: é bug de quem chama.</exception>
    public static UnitResult<Erro> Desfazer(Transacao saida, IReadOnlyCollection<Despesa> despesasPagasPelaSaida)
    {
        despesasPagasPelaSaida.ConferirDono(saida.IdUsuario, nameof(despesasPagasPelaSaida));

        IReadOnlyList<IDespesaDoCartao> doCartao = despesasPagasPelaSaida.OfType<IDespesaDoCartao>().ToList();
        if (doCartao.Count == 0)
            return ErroTransacaoNaoPagouADespesa.Instancia;

        foreach (IDespesaDoCartao despesa in doCartao)
        {
            UnitResult<Erro> desfeito = despesa.DesfazerPagamento(saida.Id);
            if (desfeito.IsFailure)
                return desfeito;
        }

        return UnitResult.Success<Erro>();
    }

    private static void ConferirUsuario(
        Transacao saida,
        Cartao cartao,
        CartoesUsuario cartoesDoUsuario,
        IReadOnlyCollection<Despesa> despesasDoMes,
        IReadOnlyCollection<Despesa> despesasPagasPelaSaida,
        TransferenciasProprias transferenciasProprias,
        EmpresasUsuario empresasUsuario)
    {
        cartao.ConferirDono(saida.IdUsuario, nameof(cartao));
        cartoesDoUsuario.ConferirDono(saida.IdUsuario, nameof(cartoesDoUsuario));
        despesasDoMes.ConferirDono(saida.IdUsuario, nameof(despesasDoMes));
        despesasPagasPelaSaida.ConferirDono(saida.IdUsuario, nameof(despesasPagasPelaSaida));
        transferenciasProprias.ConferirDono(saida.IdUsuario, nameof(transferenciasProprias));
        empresasUsuario.ConferirDono(saida.IdUsuario, nameof(empresasUsuario));
    }
}
