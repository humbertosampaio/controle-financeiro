namespace ControleFinanceiro.Domain.Shared.ValueObjects;

/// <summary>
/// O balanço de um mês: o que entrou nas contas do usuário e, da receita, o que sobra depois do que as despesas do mês já
/// pagaram e do que ainda falta pagar.
/// </summary>
public sealed class BalancoMensal : ValueObject
{
    public MesReferencia Mes { get; }

    public ComposicaoEntradas Entradas { get; }

    /// <summary>A soma dos valores efetivos dos pagamentos do mês já pagos.</summary>
    public ReaisNaoNegativo TotalPago { get; }

    /// <summary>A soma dos valores projetados dos pagamentos do mês ainda pendentes.</summary>
    public ReaisNaoNegativo TotalPendente { get; }

    /// <summary>O que sobra da receita depois de pagas todas as despesas do mês, negativo quando elas passam dela.</summary>
    public Reais SaldoPrevisto => Entradas.Receita - TotalPago - TotalPendente;

    /// <summary>Interno porque só o <see cref="Services.BalancoMensalService"/> sabe o que entra no mês.</summary>
    internal BalancoMensal(MesReferencia mes, ComposicaoEntradas entradas, ReaisNaoNegativo totalPago, ReaisNaoNegativo totalPendente)
    {
        Mes = mes;
        Entradas = entradas;
        TotalPago = totalPago;
        TotalPendente = totalPendente;
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Mes;
        yield return Entradas;
        yield return TotalPago;
        yield return TotalPendente;
    }
}
