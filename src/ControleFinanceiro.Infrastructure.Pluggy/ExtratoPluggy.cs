using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using Pluggy.SDK.Model;

namespace ControleFinanceiro.Infrastructure.Pluggy;

/// <summary>O <see cref="ExtratoOpenFinance"/> de uma conta, a partir das transações que a Pluggy devolveu.</summary>
/// <remarks>
/// O que se viu nas transações reais das contas do MeuPluggy (#29), e de que a leitura depende:
/// <list type="bullet">
/// <item>O <c>amount</c> da conta já vem com o sinal do extrato: negativo na saída, positivo na entrada.</item>
/// <item>O <c>date</c> vem em UTC, com hora, e o dia do lançamento é o de Brasília (<see cref="DatasPluggy"/>). A hora
/// não é lida: ela fica nula, como nos arquivos.</item>
/// <item>A transação <c>PENDING</c> pode sumir ou mudar, e sem webhook a mudança nunca chegaria: só a <c>POSTED</c>
/// entra.</item>
/// <item>O <c>descriptionRaw</c> é o texto do banco, e entra inteiro como descrição e como contraparte, sem regra por
/// banco. O <c>paymentData</c> não é lido.</item>
/// <item>A identidade é composta, pela data, o valor e o <c>descriptionRaw</c>, e não pelo id da Pluggy, que muda
/// quando a transação é recriada ou o banco é reconectado.</item>
/// </list>
/// </remarks>
internal static class ExtratoPluggy
{
    /// <summary>
    /// Os lançamentos efetivados com a data no período, na ordem da Pluggy. Falha quando uma transação não tem
    /// descrição, sem citar a transação.
    /// </summary>
    public static Result<ExtratoOpenFinance, FalhaOpenFinance> Criar(
        ContaOpenFinance conta,
        Periodo periodo,
        IEnumerable<Transaction> transacoes)
    {
        List<LancamentoConta> lancamentos = [];

        foreach (Transaction transacao in transacoes.Where(t => t.Status == TransactionStatus.POSTED))
        {
            DateOnly data = DatasPluggy.ObterDataBrasilia(transacao.Date);

            if (!periodo.Contem(data))
                continue;

            Result<LancamentoConta, FalhaOpenFinance> lancamento = CriarLancamento(data, transacao);

            if (lancamento.IsFailure)
                return lancamento.Error;

            lancamentos.Add(lancamento.Value);
        }

        return ExtratoOpenFinance
            .Criar(conta.Banco, conta.TipoConta, conta.SufixoConta, periodo, lancamentos)
            .MapError(FalhasPluggy.RespostaInvalida);
    }

    private static Result<LancamentoConta, FalhaOpenFinance> CriarLancamento(DateOnly data, Transaction transacao)
    {
        Reais valor = ValoresPluggy.ObterReais(transacao.Amount);

        return TextoObrigatorio
            .Criar(transacao.DescriptionRaw, "A descrição da transação")
            .MapError(_ => FalhasPluggy.RespostaInvalida("Uma transação da conta na Pluggy não tem descrição."))
            .Map(descricao => LancamentoConta.Criar(
                data,
                hora: null,
                valor,
                descricao,
                contraparte: descricao,
                categoriaBanco: null,
                IdentidadeLancamento.Composta(data).ComValor(valor).ComTexto(transacao.DescriptionRaw)));
    }
}
