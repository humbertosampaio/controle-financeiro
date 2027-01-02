using Ardalis.SmartEnum;

namespace ControleFinanceiro.Domain.Transacoes;

/// <summary>O que o dinheiro que entrou numa conta do usuário representa para ele.</summary>
public sealed class TipoEntrada : SmartEnum<TipoEntrada>
{
    /// <summary>Veio de uma empresa do usuário, e ele não a marcou como <see cref="DevolucaoAporte"/>.</summary>
    public static readonly TipoEntrada RendaEmpresa = new(nameof(RendaEmpresa), 0);

    /// <summary>O que um investimento rendeu, como juros e proventos.</summary>
    public static readonly TipoEntrada Rendimento = new(nameof(Rendimento), 1);

    /// <summary>O dinheiro investido que voltou para a conta, como no resgate e na compra cancelada.</summary>
    public static readonly TipoEntrada CapitalInvestimento = new(nameof(CapitalInvestimento), 2);

    /// <summary>Veio de outra conta do próprio usuário: não é dinheiro novo.</summary>
    public static readonly TipoEntrada ContaPropria = new(nameof(ContaPropria), 3);

    /// <summary>Uma empresa do usuário devolvendo um aporte dele, como ele a marcou.</summary>
    public static readonly TipoEntrada DevolucaoAporte = new(nameof(DevolucaoAporte), 4);

    /// <summary>
    /// Nenhum dos outros, como o Pix de outra pessoa e o reembolso. Traz também o que não se reconhece, como a transferência
    /// entre contas próprias que a fonte não identifica.
    /// </summary>
    public static readonly TipoEntrada Terceiro = new(nameof(Terceiro), 5);

    private TipoEntrada(string name, int value) : base(name, value)
    {
    }
}
