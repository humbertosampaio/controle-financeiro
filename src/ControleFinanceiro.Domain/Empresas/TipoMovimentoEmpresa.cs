using Ardalis.SmartEnum;

namespace ControleFinanceiro.Domain.Empresas;

/// <summary>O que o dinheiro que veio de uma empresa do usuário, ou foi para ela, representa para ele.</summary>
public sealed class TipoMovimentoEmpresa : SmartEnum<TipoMovimentoEmpresa>
{
    /// <summary>A entrada que veio da empresa, a não ser que o usuário a marque como <see cref="DevolucaoAporte"/>.</summary>
    public static readonly TipoMovimentoEmpresa Renda = new(nameof(Renda), 0);

    /// <summary>A saída que foi para a empresa.</summary>
    public static readonly TipoMovimentoEmpresa Aporte = new(nameof(Aporte), 1);

    /// <summary>
    /// A transação que já pagou uma despesa ou uma fatura, ou que está numa transferência própria vigente: vale o que está
    /// gravado, até o usuário desfazer.
    /// </summary>
    public static readonly TipoMovimentoEmpresa EmUso = new(nameof(EmUso), 2);

    /// <summary>A entrada que o usuário marcou como a empresa devolvendo um aporte, e que não é renda.</summary>
    public static readonly TipoMovimentoEmpresa DevolucaoAporte = new(nameof(DevolucaoAporte), 3);

    private TipoMovimentoEmpresa(string name, int value) : base(name, value)
    {
    }
}
