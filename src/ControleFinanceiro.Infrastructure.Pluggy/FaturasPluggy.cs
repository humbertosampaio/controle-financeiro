using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Infrastructure.Pluggy.Extensions;
using Pluggy.SDK.Model;

namespace ControleFinanceiro.Infrastructure.Pluggy;

/// <summary>As <see cref="Fatura"/>s fechadas de um cartão, a partir das transações e das faturas que a Pluggy devolveu.</summary>
/// <remarks>
/// O que se viu nas transações e nas faturas reais dos cartões do MeuPluggy (#29), e de que a leitura depende:
/// <list type="bullet">
/// <item>Toda transação efetivada de fatura fechada traz o <c>billId</c>. A pendente e a da fatura aberta não o trazem, e
/// ficam de fora; no Mercado Pago, as parcelas futuras vêm de uma vez assim.</item>
/// <item>O valor do cartão vem com o sinal invertido em relação ao extrato, e a data do lançamento é a da compra
/// original, como no arquivo do C6 (<see cref="TransactionExtensions"/>).</item>
/// <item>A parcela vem no <c>installmentNumber</c> e no <c>totalInstallments</c>, e não na descrição, que no Mercado
/// Pago muda entre as parcelas da mesma compra.</item>
/// <item>No Mercado Pago, o pagamento da fatura anterior vem no final <c>0000</c>, que não é um cartão: a leitura o
/// repassa como veio, e o cartão principal de cada banco (#288) vai recebê-lo.</item>
/// <item>O final de cada lançamento é o do <c>cardNumber</c>: o cartão da Pluggy reúne os cartões físico, virtual e
/// adicionais.</item>
/// <item>A identidade é composta, pela data, o valor, o <c>descriptionRaw</c> e a parcela, como no arquivo do C6.</item>
/// </list>
/// </remarks>
internal static class FaturasPluggy
{
    /// <summary>
    /// Verdadeiro quando alguma transação efetivada do período é de fatura fechada: só então vale pedir as faturas, que
    /// contam na cota mensal da Pluggy.
    /// </summary>
    public static bool TemFaturaFechada(Periodo periodo, IEnumerable<Transaction> transacoes) =>
        TransacoesFaturasFechadas(periodo, transacoes).Any();

    /// <summary>
    /// Uma fatura por <c>billId</c> das transações efetivadas do período, em ordem de vencimento. A fatura que fechou
    /// antes do início do período fica de fora. Falha quando um <c>billId</c> não está nas <paramref name="faturas"/>,
    /// quando a fatura não tem vencimento ou quando uma transação não se lê.
    /// </summary>
    public static Result<IReadOnlyList<Fatura>, FalhaOpenFinance> Criar(
        CartaoOpenFinance cartao,
        Periodo periodo,
        IEnumerable<Transaction> transacoes,
        IEnumerable<Bill> faturas)
    {
        Dictionary<string, Bill> faturasPorId = faturas.ToDictionary(f => f.Id);
        List<Fatura> lidas = [];

        foreach (IGrouping<string, Transaction> transacoesFatura in TransacoesFaturasFechadas(periodo, transacoes).GroupBy(t => t.IdFatura))
        {
            if (!faturasPorId.TryGetValue(transacoesFatura.Key, out Bill? fatura))
                return FalhasPluggy.RespostaInvalida("Uma transação do cartão aponta uma fatura que a Pluggy não lista.");

            if (fatura.FechouAntes(periodo))
                continue;

            Result<Fatura, FalhaOpenFinance> lida = CriarFatura(cartao.Banco, fatura, transacoesFatura);

            if (lida.IsFailure)
                return lida.Error;

            lidas.Add(lida.Value);
        }

        return lidas.OrderBy(f => f.Vencimento).ToList();
    }

    private static IEnumerable<Transaction> TransacoesFaturasFechadas(Periodo periodo, IEnumerable<Transaction> transacoes) =>
        transacoes.Where(t => t.EhEfetivada && t.PertenceFaturaFechada && t.LancadaEm(periodo));

    private static Result<Fatura, FalhaOpenFinance> CriarFatura(Banco banco, Bill fatura, IEnumerable<Transaction> transacoes)
    {
        if (fatura.DataVencimento is not DateOnly vencimento)
            return FalhasPluggy.RespostaInvalida("Uma fatura fechada da Pluggy não tem vencimento.");

        List<LancamentoFatura> lancamentos = [];

        foreach (Transaction transacao in transacoes)
        {
            Result<LancamentoFatura, FalhaOpenFinance> lancamento = CriarLancamento(transacao);

            if (lancamento.IsFailure)
                return lancamento.Error;

            lancamentos.Add(lancamento.Value);
        }

        return Fatura
            .Criar(banco, (VencimentoFatura)vencimento, lancamentos)
            .MapError(FalhasPluggy.RespostaInvalida);
    }

    private static Result<LancamentoFatura, FalhaOpenFinance> CriarLancamento(Transaction transacao)
    {
        Result<TextoObrigatorio, FalhaOpenFinance> descricao = transacao.ObterDescricao();

        Result<SufixoCartao, FalhaOpenFinance> sufixo = SufixoCartao
            .Criar(transacao.FinalCartao)
            .MapError(_ => FalhasPluggy.RespostaInvalida("Uma transação do cartão na Pluggy não traz o final do cartão."));

        Result<Parcela?, FalhaOpenFinance> parcela = ObterParcela(transacao);

        if (descricao.IsFailure)
            return descricao.Error;

        if (sufixo.IsFailure)
            return sufixo.Error;

        if (parcela.IsFailure)
            return parcela.Error;

        return Montar(transacao, descricao.Value, parcela.Value)
            .Map(lancamento => LancamentoFatura.Criar(lancamento, sufixo.Value));
    }

    private static Result<LancamentoCartao, FalhaOpenFinance> Montar(Transaction transacao, TextoObrigatorio descricao, Parcela? parcela)
    {
        DateOnly data = transacao.DataCompra;
        Reais valor = transacao.ValorCartao;

        IdentidadeLancamento identidade = IdentidadeLancamento.Composta(data)
            .ComValor(valor)
            .ComTexto(transacao.DescriptionRaw)
            .ComParcela(parcela);

        if (!transacao.EhPagamentoFaturaAnterior)
            return LancamentoCartao.Criar(data, hora: null, valor, descricao, contraparte: null, parcela, categoriaBanco: null, identidade);

        return ReaisPositivo
            .Criar(valor)
            .MapError(_ => FalhasPluggy.RespostaInvalida("Um pagamento da fatura anterior na Pluggy tem o valor de uma compra."))
            .Map(valorPagamento => LancamentoCartao.PagamentoFaturaAnterior(
                data,
                hora: null,
                valorPagamento,
                descricao,
                contraparte: null,
                categoriaBanco: null,
                identidade));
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
