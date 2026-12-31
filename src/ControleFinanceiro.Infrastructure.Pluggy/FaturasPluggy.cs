using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Infrastructure.Pluggy.Extensions;
using Pluggy.SDK.Model;

namespace ControleFinanceiro.Infrastructure.Pluggy;

/// <summary>As <see cref="FaturaOpenFinance"/>s fechadas de um cartão, a partir das transações e das faturas que a Pluggy devolveu.</summary>
/// <remarks>
/// O que se viu nas transações e nas faturas reais dos cartões do MeuPluggy (#29), e de que a leitura depende:
/// <list type="bullet">
/// <item>Toda transação efetivada de fatura fechada traz o <c>billId</c>. A pendente e a da fatura aberta não o trazem, e
/// ficam de fora; no Mercado Pago, as parcelas futuras vêm de uma vez assim.</item>
/// <item>O valor do cartão vem com o sinal invertido em relação ao extrato, e a data do lançamento é a da compra
/// original (<see cref="TransactionExtensions"/>).</item>
/// <item>A parcela vem no <c>installmentNumber</c> e no <c>totalInstallments</c>, e não na descrição, que no Mercado
/// Pago muda entre as parcelas da mesma compra.</item>
/// <item>O pagamento da fatura anterior vem com o <c>operationType</c> <c>PAGAMENTO_FATURA</c> e sai à parte dos
/// lançamentos, como <see cref="PagamentoFaturaAnterior"/>. No Mercado Pago, ele vem no final <c>0000</c>, que não é um
/// cartão: a leitura o repassa como veio, e a importação o guarda no cartão principal.</item>
/// <item>O final de cada lançamento é o do <c>cardNumber</c>: o cartão da Pluggy reúne os cartões físico, virtual e
/// adicionais.</item>
/// <item>A identidade é composta, pela data, o valor, o <c>descriptionRaw</c> e a parcela.</item>
/// <item>Toda fatura trouxe o <c>billClosingDate</c>, em UTC e com hora, e o dia dele vira o fechamento da
/// <see cref="FaturaOpenFinance"/>, de onde a importação estima o ciclo dos cartões novos (<see cref="CicloFatura.Estimar"/>). A
/// fatura sem ele fica sem fechamento, e basta uma assim para o ciclo cair no padrão.</item>
/// <item>O total da fatura é o <c>totalAmount</c>, e a leitura espera nele o sinal da cobrança: positivo quando a fatura
/// cobra, negativo quando sobra crédito. Os encargos do <c>financeCharges</c> não se somam a ele nem viram lançamento: o
/// encargo listado também vem como transação, e somá-lo contaria em dobro.</item>
/// <item>O <c>/bills</c> lista as faturas fechadas do cartão sem filtro de data, numa página de 500 por padrão. A fatura começa
/// no dia seguinte ao fechamento da anterior, a de maior fechamento antes do dela na lista: quando esse dia é antes do
/// início do período, os lançamentos anteriores a ele ficariam de fora, e a fatura inteira fica de fora, para não entrar
/// cortada. Pelo mesmo motivo, fica de fora a que fechou depois do fim do período. Sem anterior na lista, ou
/// sem fechamento, ela entra.</item>
/// </list>
/// </remarks>
public static class FaturasPluggy
{
    /// <summary>
    /// Verdadeiro quando alguma transação efetivada do período é de fatura fechada: só então vale pedir as faturas. É
    /// economia: a cota mensal das faturas é da rede Open Finance e conta as buscas da Pluggy na instituição, e não o nosso
    /// pedido (veja o <c>docs/pluggy.md</c>).
    /// </summary>
    public static bool TemFaturaFechada(Periodo periodo, IEnumerable<Transaction> transacoes) =>
        TransacoesFaturasFechadas(periodo, transacoes).Any();

    /// <summary>
    /// Uma fatura por <c>billId</c> das transações efetivadas do período, em ordem de vencimento. A fatura que
    /// fechou ou começou antes do início do período, ou fechou depois do fim, fica de fora, para não entrar cortada. Da sem
    /// anterior na lista não se sabe o começo, e da sem fechamento, nenhuma das pontas: elas entram, e podem vir só com
    /// parte das transações. Falha quando um <c>billId</c> não está nas <paramref name="faturas"/>, quando a fatura não tem
    /// vencimento ou quando uma transação não se lê.
    /// </summary>
    public static Result<IReadOnlyList<FaturaOpenFinance>, FalhaOpenFinance> Criar(
        CartaoOpenFinance cartao,
        Periodo periodo,
        IEnumerable<Transaction> transacoes,
        IEnumerable<Bill> faturas)
    {
        Dictionary<string, Bill> faturasPorId = faturas.ToDictionary(f => f.Id);
        List<FaturaOpenFinance> lidas = [];

        foreach (IGrouping<string, Transaction> transacoesFatura in TransacoesFaturasFechadas(periodo, transacoes).GroupBy(t => t.IdFatura))
        {
            if (!faturasPorId.TryGetValue(transacoesFatura.Key, out Bill? fatura))
                return FalhasPluggy.RespostaInvalida("Uma transação do cartão aponta uma fatura que a Pluggy não lista.");

            if (!fatura.FechouEm(periodo) || fatura.ComecouAntes(periodo, faturasPorId.Values))
                continue;

            Result<FaturaOpenFinance, FalhaOpenFinance> lida = CriarFatura(cartao.Banco, fatura, transacoesFatura);

            if (lida.IsFailure)
                return lida.Error;

            lidas.Add(lida.Value);
        }

        return lidas.OrderBy(f => f.Vencimento).ToList();
    }

    private static IEnumerable<Transaction> TransacoesFaturasFechadas(Periodo periodo, IEnumerable<Transaction> transacoes) =>
        transacoes.Where(t => t.EhEfetivada && t.PertenceFaturaFechada && t.LancadaEm(periodo));

    private static Result<FaturaOpenFinance, FalhaOpenFinance> CriarFatura(Banco banco, Bill fatura, IEnumerable<Transaction> transacoes)
    {
        if (fatura.DataVencimento is not DateOnly vencimento)
            return FalhasPluggy.RespostaInvalida("Uma fatura fechada da Pluggy não tem vencimento.");

        List<LancamentoFatura> lancamentos = [];
        List<PagamentoFaturaAnterior> pagamentosAnteriores = [];

        foreach (Transaction transacao in transacoes)
        {
            if (transacao.EhPagamentoFaturaAnterior)
            {
                Result<PagamentoFaturaAnterior, FalhaOpenFinance> pagamento = CriarPagamentoAnterior(transacao);

                if (pagamento.IsFailure)
                    return pagamento.Error;

                pagamentosAnteriores.Add(pagamento.Value);
                continue;
            }

            Result<LancamentoFatura, FalhaOpenFinance> lancamento = CriarLancamento(transacao);

            if (lancamento.IsFailure)
                return lancamento.Error;

            lancamentos.Add(lancamento.Value);
        }

        return FaturaOpenFinance
            .Criar(banco, (VencimentoFatura)vencimento, fatura.DataFechamento, fatura.TotalCobrado, lancamentos, pagamentosAnteriores)
            .MapError(FalhasPluggy.RespostaInvalida);
    }

    private static Result<PagamentoFaturaAnterior, FalhaOpenFinance> CriarPagamentoAnterior(Transaction transacao)
    {
        Result<TextoObrigatorio, FalhaOpenFinance> descricao = transacao.ObterDescricao();
        Result<SufixoCartao, FalhaOpenFinance> sufixo = ObterSufixo(transacao);

        Result<ReaisNaoNegativo, FalhaOpenFinance> valor = ReaisNaoNegativo
            .Criar(transacao.ValorCartao)
            .MapError(_ => FalhasPluggy.RespostaInvalida("Um pagamento da fatura anterior na Pluggy tem o valor de uma compra."));

        return Result
            .Combine<FalhaOpenFinance>(descricao, sufixo, valor)
            .Map(() => PagamentoFaturaAnterior.Criar(transacao.DataCompra, valor.Value, descricao.Value, sufixo.Value));
    }

    private static Result<SufixoCartao, FalhaOpenFinance> ObterSufixo(Transaction transacao)
    {
        return SufixoCartao
            .Criar(transacao.FinalCartao)
            .MapError(_ => FalhasPluggy.RespostaInvalida("Uma transação do cartão na Pluggy não traz o final do cartão."));
    }

    private static Result<LancamentoFatura, FalhaOpenFinance> CriarLancamento(Transaction transacao)
    {
        Result<TextoObrigatorio, FalhaOpenFinance> descricao = transacao.ObterDescricao();
        Result<SufixoCartao, FalhaOpenFinance> sufixo = ObterSufixo(transacao);
        Result<Parcela?, FalhaOpenFinance> parcela = ObterParcela(transacao);

        return Result
            .Combine<FalhaOpenFinance>(descricao, sufixo, parcela)
            .Map(() => LancamentoFatura.Criar(Montar(transacao, descricao.Value, parcela.Value), sufixo.Value));
    }

    private static LancamentoCartao Montar(Transaction transacao, TextoObrigatorio descricao, Parcela? parcela)
    {
        DateOnly data = transacao.DataCompra;
        Reais valor = transacao.ValorCartao;

        IdentidadeLancamento identidade = IdentidadeLancamento.Composta(data)
            .ComValor(valor)
            .ComTexto(transacao.DescriptionRaw)
            .ComParcela(parcela);

        return LancamentoCartao.Criar(data, hora: null, valor, descricao, textoContraparte: null, parcela, categoriaBanco: null, identidade);
    }

    private static Result<Parcela?, FalhaOpenFinance> ObterParcela(Transaction transacao)
    {
        if (transacao.NumeroETotalParcela is not var (numero, total))
            return Result.Success<Parcela?, FalhaOpenFinance>(null);

        return Parcela
            .Criar(numero, total)
            .Map(Parcela? (p) => p)
            .MapError(_ => FalhasPluggy.RespostaInvalida("Uma parcela do cartão na Pluggy tem o número fora do total."));
    }
}
