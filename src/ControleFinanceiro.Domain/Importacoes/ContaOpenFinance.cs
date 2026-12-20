using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>Uma conta da conexão, com o tipo e o final, que acham a conta cadastrada.</summary>
public sealed class ContaOpenFinance : OrigemOpenFinance
{
    public TipoConta TipoConta { get; }
    public SufixoConta SufixoConta { get; }

    private ContaOpenFinance(Banco banco, ReferenciaOpenFinance referencia, TipoConta tipoConta, SufixoConta sufixoConta)
        : base(banco, referencia)
    {
        TipoConta = tipoConta;
        SufixoConta = sufixoConta;
    }

    public static ContaOpenFinance Criar(Banco banco, ReferenciaOpenFinance referencia, TipoConta tipoConta, SufixoConta sufixoConta) =>
        new(banco, referencia, tipoConta, sufixoConta);

    protected override IEnumerable<object?> ComponentesIgualdadeOrigem()
    {
        yield return TipoConta;
        yield return SufixoConta;
    }
}
