using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Projeta a despesa que cada recorrente prevê num mês: a recorrente guarda o padrão que se repete todo mês, e a despesa
/// projetada é a desse padrão num mês de referência. O mesmo mês projetado de novo dá a mesma despesa, com o mesmo id
/// (<see cref="IdDespesa.DaRecorrente"/>).
/// </summary>
public static class ProjecaoDespesasRecorrentesService
{
    /// <summary>
    /// As despesas do mês: as gravadas e a que cada recorrente vigente e ainda sem despesa nele prevê, pelo ciclo atual do
    /// cartão, cada uma com o pagamento dela no mês (<see cref="PagamentoDespesaMesService"/>). A gravada vence a projetada.
    /// Nada é gravado, e nenhuma despesa muda.
    /// </summary>
    /// <param name="recorrentes">Todas as despesas recorrentes do usuário.</param>
    /// <param name="cartoesUsuario">Todos os cartões do usuário, entre eles o de cada recorrente no crédito.</param>
    /// <param name="gravadasMes">Todas as despesas gravadas do usuário com pagamento no mês, de recorrente ou não.</param>
    /// <param name="importacoesFaturas">As importações de fatura do usuário, entre elas as das que vencem no mês.</param>
    /// <param name="pagamentosFaturas">Todos os pagamentos de fatura do usuário.</param>
    /// <exception cref="ArgumentException">
    /// Quando uma das listas traz item de outro usuário, uma gravada é de outro mês ou repete a recorrente de outra, ou falta
    /// na lista a recorrente de uma gravada ou o cartão de uma recorrente: é bug de quem chama.
    /// </exception>
    public static DespesasMes ProjetarMes(
        IdUsuario idUsuario,
        IReadOnlyCollection<DespesaRecorrente> recorrentes,
        CartoesUsuario cartoesUsuario,
        IReadOnlyCollection<Despesa> gravadasMes,
        IReadOnlyCollection<ImportacaoFatura> importacoesFaturas,
        PagamentosFaturas pagamentosFaturas,
        MesReferencia mesReferencia)
    {
        recorrentes.ConferirDono(idUsuario, nameof(recorrentes));
        cartoesUsuario.ConferirDono(idUsuario, nameof(cartoesUsuario));
        gravadasMes.ConferirDono(idUsuario, nameof(gravadasMes));
        importacoesFaturas.ConferirDono(idUsuario, nameof(importacoesFaturas));
        pagamentosFaturas.ConferirDono(idUsuario, nameof(pagamentosFaturas));

        DespesaAdiada[] adiadasMes = gravadasMes.OfType<DespesaAdiada>().ToArray();

        IEnumerable<DespesaMes> gravadas = gravadasMes
            .Select(despesa => ClassificarGravada(
                despesa,
                ObterPagamento(despesa, mesReferencia, pagamentosFaturas),
                recorrentes,
                cartoesUsuario,
                adiadasMes,
                importacoesFaturas,
                mesReferencia));
        IEnumerable<DespesaMes> projetadas = ListarVigentesSemDespesa(recorrentes, gravadasMes, mesReferencia)
            .Select(recorrente => ClassificarProjetada(recorrente, cartoesUsuario, adiadasMes, importacoesFaturas, pagamentosFaturas, mesReferencia));

        return new DespesasMes(mesReferencia, gravadas.Concat(projetadas));
    }

    /// <exception cref="ArgumentException">Quando a despesa não tem pagamento no mês: é bug de quem chama.</exception>
    private static Pagamento ObterPagamento(Despesa despesa, MesReferencia mesReferencia, PagamentosFaturas pagamentosFaturas)
    {
        return PagamentoDespesaMesService
            .Obter(despesa, mesReferencia, pagamentosFaturas)
            .GetValueOrThrow(new ArgumentException("A lista traz uma despesa de outro mês.", nameof(despesa)));
    }

    /// <summary>Lê a despesa, a recorrente dela, os cartões e as importações, por isso mora aqui.</summary>
    private static DespesaMesGravada ClassificarGravada(
        Despesa despesa,
        Pagamento pagamento,
        IReadOnlyCollection<DespesaRecorrente> recorrentes,
        CartoesUsuario cartoesUsuario,
        DespesaAdiada[] adiadasMes,
        IReadOnlyCollection<ImportacaoFatura> importacoesFaturas,
        MesReferencia mesReferencia)
    {
        if (despesa is not DespesaAdiada { AguardaCobranca: true, IdDespesaRecorrente: IdDespesaRecorrente idRecorrente } adiada)
            return DespesaMesGravada.Registrada(despesa, pagamento);

        DespesaRecorrente recorrente = recorrentes
            .TryFirst(r => r.Id == idRecorrente)
            .GetValueOrThrow(new ArgumentException("A recorrente de uma despesa gravada não está na lista.", nameof(recorrentes)));

        if (!LigacaoRecorrenteService.TemFaturaImportada(recorrente, cartoesUsuario, importacoesFaturas, mesReferencia))
            return DespesaMesGravada.Registrada(despesa, pagamento);

        return DespesaMesGravada.AConferir(
            adiada,
            pagamento,
            LigacaoRecorrenteService.PossuiCompraCandidata(recorrente, cartoesUsuario, adiadasMes, mesReferencia));
    }

    /// <summary>Lê a recorrente, os cartões, as despesas e as importações, por isso mora aqui.</summary>
    private static DespesaMesProjetada ClassificarProjetada(
        DespesaRecorrente recorrente,
        CartoesUsuario cartoesUsuario,
        DespesaAdiada[] adiadasMes,
        IReadOnlyCollection<ImportacaoFatura> importacoesFaturas,
        PagamentosFaturas pagamentosFaturas,
        MesReferencia mesReferencia)
    {
        DespesaInteira despesa = Projetar(recorrente, cartoesUsuario, mesReferencia);
        Pagamento pagamento = ObterPagamento(despesa, mesReferencia, pagamentosFaturas);

        if (despesa is not DespesaAdiada adiada
            || !LigacaoRecorrenteService.TemFaturaImportada(recorrente, cartoesUsuario, importacoesFaturas, mesReferencia))
            return DespesaMesProjetada.Prevista(despesa, pagamento);

        return DespesaMesProjetada.AConferir(
            adiada,
            pagamento,
            LigacaoRecorrenteService.PossuiCompraCandidata(recorrente, cartoesUsuario, adiadasMes, mesReferencia));
    }

    /// <summary>As recorrentes vigentes no mês que não têm nenhuma das <paramref name="despesasMes"/>.</summary>
    /// <param name="despesasMes">As despesas do mês de referência.</param>
    internal static IReadOnlyList<DespesaRecorrente> ListarVigentesSemDespesa(
        IEnumerable<DespesaRecorrente> recorrentes,
        IEnumerable<Despesa> despesasMes,
        MesReferencia mesReferencia)
    {
        HashSet<IdDespesaRecorrente> idsComDespesa = despesasMes
            .Select(despesa => despesa.IdDespesaRecorrente)
            .OfType<IdDespesaRecorrente>()
            .ToHashSet();

        return recorrentes
            .Where(recorrente => recorrente.EstaVigenteEm(mesReferencia))
            .Where(recorrente => !idsComDespesa.Contains(recorrente.Id))
            .ToArray();
    }

    /// <summary>A despesa da recorrente no mês, com o cartão dela quando é no crédito.</summary>
    /// <exception cref="ArgumentException">Quando o cartão da recorrente no crédito não está na lista: é bug de quem chama.</exception>
    private static DespesaInteira Projetar(DespesaRecorrente recorrente, CartoesUsuario cartoesUsuario, MesReferencia mesReferencia)
    {
        if (recorrente.IdCartao is not IdCartao idCartao)
            return ProjetarComPagamentoImediato(recorrente, mesReferencia);

        return ProjetarComPagamentoAdiado(recorrente, cartoesUsuario[idCartao], mesReferencia);
    }

    /// <summary>
    /// A despesa do mês de uma recorrente paga sem cartão, ainda pendente: a data e o pagamento projetado ficam no
    /// próprio mês.
    /// </summary>
    /// <remarks>
    /// Lê só a recorrente, mas fica no serviço: movê-lo faria a recorrente criar um agregado de outro tipo, e o par
    /// <see cref="ProjetarComPagamentoAdiado"/> precisa ficar aqui porque lê também o cartão.
    /// </remarks>
    /// <exception cref="ArgumentException">Quando a despesa recorrente é no crédito.</exception>
    public static DespesaSimples ProjetarComPagamentoImediato(DespesaRecorrente despesaRecorrente, MesReferencia mesReferencia)
    {
        if (despesaRecorrente.FormaPagamento == FormaPagamento.Credito)
            throw new ArgumentException("A despesa recorrente no crédito precisa do cartão.", nameof(despesaRecorrente));

        // O Prever só recusa o crédito, que já ficou de fora.
        return DespesaSimples
            .Prever(
                despesaRecorrente.IdUsuario,
                despesaRecorrente.IdBeneficiario,
                despesaRecorrente.Descricao,
                despesaRecorrente.IdCategoria,
                dataOcorrencia: mesReferencia.NoDia(despesaRecorrente.DiaOcorrencia),
                despesaRecorrente.FormaPagamento,
                despesaRecorrente.Valor,
                despesaRecorrente.Id)
            .Value;
    }

    /// <summary>
    /// A despesa do mês de uma recorrente no crédito: o pagamento fica no vencimento do cartão no mês de referência, e
    /// a data, no mês da compra que cai na fatura desse vencimento, de zero a dois meses antes.
    /// </summary>
    /// <param name="cartao">
    /// O cartão da despesa recorrente. A posse foi conferida na criação da recorrente: outro cartão é erro de
    /// quem chama.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Quando a despesa recorrente não é no crédito ou o cartão não é o dela.
    /// </exception>
    public static DespesaAdiada ProjetarComPagamentoAdiado(
        DespesaRecorrente despesaRecorrente,
        Cartao cartao,
        MesReferencia mesReferencia)
    {
        if (despesaRecorrente.FormaPagamento != FormaPagamento.Credito)
            throw new ArgumentException("Só a despesa recorrente no crédito tem cartão.", nameof(despesaRecorrente));

        if (cartao.Id != despesaRecorrente.IdCartao)
            throw new ArgumentException("O cartão não é o da despesa recorrente.", nameof(cartao));

        return DespesaAdiada.Prever(
            despesaRecorrente.IdUsuario,
            despesaRecorrente.IdBeneficiario,
            despesaRecorrente.Descricao,
            despesaRecorrente.IdCategoria,
            dataOcorrencia: cartao.DataOcorrenciaQueVenceEm(mesReferencia, despesaRecorrente.DiaOcorrencia),
            despesaRecorrente.Valor,
            cartao.Id,
            cartao.ObterVencimentoNoMes(mesReferencia),
            despesaRecorrente.Id);
    }
}
