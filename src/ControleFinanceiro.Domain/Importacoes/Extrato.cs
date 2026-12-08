using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// O extrato de uma conta: a conta, o período e os lançamentos. O que veio de um arquivo é o
/// <see cref="ExtratoArquivo"/>, com o saldo de cada dia contábil, e o que veio do Open Finance, o
/// <see cref="ExtratoOpenFinance"/>, sem saldos. Da conta, só o banco, o tipo e o sufixo: o número completo, a agência
/// e o titular não entram nele.
/// </summary>
/// <remarks>
/// Dois extratos de fontes diferentes nunca são iguais, mesmo com os mesmos lançamentos.
/// </remarks>
public abstract class Extrato : ValueObject
{
    public Banco Banco { get; }
    public TipoConta TipoConta { get; }
    public SufixoConta SufixoConta { get; }
    public Periodo Periodo { get; }

    /// <summary>Os lançamentos na ordem da fonte, como a <see cref="Services.LoteTransacoesContaFactory"/> os recebe.</summary>
    public IReadOnlyList<LancamentoConta> Lancamentos { get; }

    protected Extrato(
        Banco banco,
        TipoConta tipoConta,
        SufixoConta sufixoConta,
        Periodo periodo,
        IEnumerable<LancamentoConta> lancamentos)
    {
        Banco = banco;
        TipoConta = tipoConta;
        SufixoConta = sufixoConta;
        Periodo = periodo;
        Lancamentos = lancamentos.ToList().AsReadOnly();
    }

    /// <summary>Os componentes de igualdade que só a fonte da filha tem.</summary>
    protected abstract IEnumerable<object?> ComponentesIgualdadeFonte();

    protected sealed override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Banco;
        yield return TipoConta;
        yield return SufixoConta;
        yield return Periodo;

        foreach (LancamentoConta lancamento in Lancamentos)
            yield return lancamento;

        foreach (object? componente in ComponentesIgualdadeFonte())
            yield return componente;
    }
}
