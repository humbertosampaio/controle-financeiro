using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// Uma conta ou um cartão que uma conexão do Open Finance dá a ler: a <see cref="ContaOpenFinance"/> ou o
/// <see cref="CartaoOpenFinance"/>.
/// </summary>
public abstract class OrigemOpenFinance : ValueObject
{
    public Banco Banco { get; }

    /// <summary>Com o que se pede a leitura da origem à fonte, na mesma sincronização.</summary>
    public ReferenciaOpenFinance Referencia { get; }

    protected OrigemOpenFinance(Banco banco, ReferenciaOpenFinance referencia)
    {
        Banco = banco;
        Referencia = referencia;
    }

    /// <summary>Os componentes de igualdade que só a filha tem.</summary>
    protected abstract IEnumerable<object?> ComponentesIgualdadeOrigem();

    protected sealed override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Banco;
        yield return Referencia;

        foreach (object? componente in ComponentesIgualdadeOrigem())
            yield return componente;
    }
}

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

/// <summary>
/// Um cartão da conexão. Não traz final: o cartão da fonte pode reunir vários cartões, e cada lançamento da fatura traz
/// o final de quem fez a compra.
/// </summary>
public sealed class CartaoOpenFinance : OrigemOpenFinance
{
    private CartaoOpenFinance(Banco banco, ReferenciaOpenFinance referencia) : base(banco, referencia)
    {
    }

    public static CartaoOpenFinance Criar(Banco banco, ReferenciaOpenFinance referencia) => new(banco, referencia);

    protected override IEnumerable<object?> ComponentesIgualdadeOrigem() => [];
}
