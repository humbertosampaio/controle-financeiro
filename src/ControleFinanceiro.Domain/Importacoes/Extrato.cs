using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// O extrato de uma conta pelo Open Finance: a conta, o período e os lançamentos, sem saldos diários, porque a fonte só
/// informa o saldo atual. Da conta, só o banco, o tipo e o sufixo: o número completo, a agência e o titular não entram
/// nele. Só existe com todos os lançamentos dentro do período.
/// </summary>
/// <remarks>
/// Sem os saldos, a conferência que sobra é a da <see cref="ConferenciaSomaPeriodo"/>, que compara a soma dos
/// lançamentos com a das transações já gravadas no período.
/// </remarks>
public sealed class Extrato : ValueObject
{
    public Banco Banco { get; }
    public TipoConta TipoConta { get; }
    public SufixoConta SufixoConta { get; }
    public Periodo Periodo { get; }

    /// <summary>Os lançamentos na ordem da fonte, como a <see cref="Services.LoteTransacoesContaFactory"/> os recebe.</summary>
    public IReadOnlyList<LancamentoConta> Lancamentos { get; }

    private Extrato(
        Banco banco,
        TipoConta tipoConta,
        SufixoConta sufixoConta,
        Periodo periodo,
        LancamentoConta[] lancamentos)
    {
        Banco = banco;
        TipoConta = tipoConta;
        SufixoConta = sufixoConta;
        Periodo = periodo;
        Lancamentos = lancamentos.AsReadOnly();
    }

    /// <summary>
    /// Falha quando algum lançamento tem a data fora do período: a fonte filtra pelo período, então um lançamento fora
    /// dele é erro de quem montou a consulta. A mensagem cita só as datas.
    /// </summary>
    public static Result<Extrato> Criar(
        Banco banco,
        TipoConta tipoConta,
        SufixoConta sufixoConta,
        Periodo periodo,
        IEnumerable<LancamentoConta> lancamentos)
    {
        LancamentoConta[] lancamentosExtrato = lancamentos.ToArray();

        return ConferirPeriodo(periodo, lancamentosExtrato)
            .Map(() => new Extrato(banco, tipoConta, sufixoConta, periodo, lancamentosExtrato));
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

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Banco;
        yield return TipoConta;
        yield return SufixoConta;
        yield return Periodo;

        foreach (LancamentoConta lancamento in Lancamentos)
            yield return lancamento;
    }
}
