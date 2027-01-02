using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Infrastructure.Pluggy.Extensions;
using Pluggy.SDK.Model;

namespace ControleFinanceiro.Infrastructure.Pluggy;

/// <summary>O <see cref="Extrato"/> de uma conta, a partir das transações que a Pluggy devolveu.</summary>
/// <remarks>
/// O que se viu nas transações reais das contas do MeuPluggy (#29), e de que a leitura depende:
/// <list type="bullet">
/// <item>O <c>amount</c> da conta já vem com o sinal do extrato: negativo na saída, positivo na entrada.</item>
/// <item>O <c>date</c> vem em UTC, com hora, e o dia do lançamento é o de Brasília (<see cref="DatasPluggy"/>). A hora
/// não é lida: ela fica nula.</item>
/// <item>A transação <c>PENDING</c> pode sumir ou mudar, e sem webhook a mudança nunca chegaria: só a <c>POSTED</c>
/// entra.</item>
/// <item>O <c>descriptionRaw</c> é o texto do banco, e entra inteiro como descrição e como texto da contraparte, sem
/// regra por banco.</item>
/// <item>O <c>paymentData</c> só diz a titularidade e o banco da contraparte, e pode faltar ou vir incompleto. O
/// <c>payer</c> é o titular da conta na saída, e o <c>receiver</c>, na entrada. O documento
/// (<c>documentNumber.value</c>) é aceito com ou sem máscara, e o que não dá para ler deixa a titularidade não informada. O
/// banco é o <c>routingNumberISPB</c>. Os documentos são só comparados, e nome, conta e agência não são lidos.</item>
/// <item>Toda operação de aplicação vem com o <c>operationType</c> <c>RESGATE_APLIC_FINANCEIRA</c>, inclusive a saída e o
/// rendimento. Na entrada, a <c>categoryId</c> <c>03060000</c> (juros e dividendos) ou <c>03010000</c> (investimento
/// automático) é rendimento, e o resto, inclusive sem categoria, é capital. A saída é sempre capital. O
/// <c>RENDIMENTO_APLIC_FINANCEIRA</c>, cuja entrada é rendimento com qualquer categoria, está na documentação da Pluggy, e
/// não foi visto. A venda de ações pode vir na categoria dos proventos, e então conta como rendimento: nenhum campo a
/// separa.</item>
/// <item>A identidade é composta, pela data, o valor e o <c>descriptionRaw</c>, e não pelo id da Pluggy, que muda
/// quando a transação é recriada ou o banco é reconectado.</item>
/// </list>
/// </remarks>
public static class ExtratoPluggy
{
    /// <summary>
    /// Os lançamentos efetivados com a data no período, na ordem da Pluggy. Falha quando uma transação não tem
    /// descrição, sem citar a transação.
    /// </summary>
    public static Result<Extrato, FalhaOpenFinance> Criar(
        ContaOpenFinance conta,
        Periodo periodo,
        IEnumerable<Transaction> transacoes)
    {
        List<LancamentoConta> lancamentos = [];

        foreach (Transaction transacao in transacoes.Where(t => t.EhEfetivada && t.LancadaEm(periodo)))
        {
            Result<LancamentoConta, FalhaOpenFinance> lancamento = CriarLancamento(transacao);

            if (lancamento.IsFailure)
                return lancamento.Error;

            lancamentos.Add(lancamento.Value);
        }

        return Extrato
            .Criar(conta.Banco, conta.TipoConta, conta.SufixoConta, periodo, lancamentos)
            .MapError(FalhasPluggy.RespostaInvalida);
    }

    private static Result<LancamentoConta, FalhaOpenFinance> CriarLancamento(Transaction transacao)
    {
        DateOnly data = transacao.DataLancamento;
        Reais valor = transacao.ValorConta;

        return transacao
            .ObterDescricao()
            .Map(descricao => LancamentoConta.Criar(
                data,
                hora: null,
                valor,
                descricao,
                transacao.ObterContraparte(descricao),
                categoriaBanco: null,
                transacao.OperacaoInvestimento,
                IdentidadeLancamento.Composta(data).ComValor(valor).ComTexto(transacao.DescriptionRaw)));
    }
}
