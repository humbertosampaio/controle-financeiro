using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// O extrato que veio do Open Finance: os lançamentos do período, sem saldos diários, porque a fonte só informa o
/// saldo atual. Só existe com todos os lançamentos dentro do período.
/// </summary>
/// <remarks>
/// Sem os saldos, a conferência que sobra é a da <see cref="ConferenciaSomaPeriodo"/>, que compara a soma dos
/// lançamentos com a das transações já gravadas no período.
/// </remarks>
public sealed class ExtratoOpenFinance : Extrato
{
    private ExtratoOpenFinance(
        Banco banco,
        TipoConta tipoConta,
        SufixoConta sufixoConta,
        Periodo periodo,
        IEnumerable<LancamentoConta> lancamentos)
            : base(banco, tipoConta, sufixoConta, periodo, lancamentos)
    {
    }

    /// <summary>
    /// Falha quando algum lançamento tem a data fora do período: a fonte filtra pelo período, então um lançamento fora
    /// dele é erro de quem montou a consulta. A mensagem cita só as datas.
    /// </summary>
    public static Result<ExtratoOpenFinance> Criar(
        Banco banco,
        TipoConta tipoConta,
        SufixoConta sufixoConta,
        Periodo periodo,
        IEnumerable<LancamentoConta> lancamentos)
    {
        LancamentoConta[] lancamentosExtrato = lancamentos.ToArray();

        return ConferirPeriodo(periodo, lancamentosExtrato)
            .Map(() => new ExtratoOpenFinance(banco, tipoConta, sufixoConta, periodo, lancamentosExtrato));
    }

    private static Result ConferirPeriodo(Periodo periodo, IEnumerable<LancamentoConta> lancamentos)
    {
        List<DateOnly> diasForaPeriodo = lancamentos
            .Select(l => l.Data)
            .Where(data => !periodo.Contem(data))
            .Distinct()
            .Order()
            .ToList();

        return Result.SuccessIf(
            diasForaPeriodo.Count == 0,
            $"O extrato traz lançamentos fora do período nestes dias: {string.Join(", ", diasForaPeriodo.Select(d => d.ToStringPtBr()))}.");
    }

    protected override IEnumerable<object?> ComponentesIgualdadeFonte() => [];
}
