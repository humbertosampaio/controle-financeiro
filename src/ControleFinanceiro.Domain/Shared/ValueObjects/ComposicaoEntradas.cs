using ControleFinanceiro.Domain.Shared.Extensions;

namespace ControleFinanceiro.Domain.Shared.ValueObjects;

/// <summary>
/// O dinheiro que entrou nas contas do usuário num mês, dividido pelo que cada entrada é. Só uma parte é
/// <see cref="Receita"/>: o resto é dinheiro que já era dele.
/// </summary>
public sealed class ComposicaoEntradas : ValueObject
{
    public ReaisNaoNegativo RendaEmpresas { get; }

    /// <summary>O que os investimentos renderam.</summary>
    public ReaisNaoNegativo Rendimentos { get; }

    /// <summary>O que não é de nenhuma das outras partes, como o Pix de outra pessoa.</summary>
    public ReaisNaoNegativo Terceiros { get; }

    public ReaisNaoNegativo ContasProprias { get; }

    public ReaisNaoNegativo DevolucoesAporte { get; }

    /// <summary>O dinheiro investido que voltou para a conta.</summary>
    public ReaisNaoNegativo CapitalInvestimento { get; }

    /// <summary>O dinheiro novo: as empresas, os rendimentos e os terceiros.</summary>
    public ReaisNaoNegativo Receita => Somar(RendaEmpresas, Rendimentos, Terceiros);

    /// <summary>Tudo o que entrou, com o que não é receita.</summary>
    public ReaisNaoNegativo Total => Somar(Receita, ContasProprias, DevolucoesAporte, CapitalInvestimento);

    /// <summary>
    /// Interno porque só o <see cref="Services.BalancoMensalService"/> sabe que cada entrada está numa parte só.
    /// </summary>
    internal ComposicaoEntradas(
        ReaisNaoNegativo rendaEmpresas,
        ReaisNaoNegativo rendimentos,
        ReaisNaoNegativo terceiros,
        ReaisNaoNegativo contasProprias,
        ReaisNaoNegativo devolucoesAporte,
        ReaisNaoNegativo capitalInvestimento)
    {
        RendaEmpresas = rendaEmpresas;
        Rendimentos = rendimentos;
        Terceiros = terceiros;
        ContasProprias = contasProprias;
        DevolucoesAporte = devolucoesAporte;
        CapitalInvestimento = capitalInvestimento;
    }

    private static ReaisNaoNegativo Somar(params ReaisNaoNegativo[] partes) => partes.Sum(parte => parte);

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return RendaEmpresas;
        yield return Rendimentos;
        yield return Terceiros;
        yield return ContasProprias;
        yield return DevolucoesAporte;
        yield return CapitalInvestimento;
    }
}
