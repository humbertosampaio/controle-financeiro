using Ardalis.SmartEnum;

namespace ControleFinanceiro.Domain.Transacoes;

/// <summary>
/// Se um lançamento da conta é de uma operação de investimento, e de que parte dela é o dinheiro, pelo que a fonte informou.
/// </summary>
public sealed class OperacaoInvestimento : SmartEnum<OperacaoInvestimento>
{
    /// <summary>A fonte não informa operação de investimento: o lançamento é de outra coisa, como um Pix, ou ela só não diz.</summary>
    public static readonly OperacaoInvestimento NaoInformada = new(nameof(NaoInformada), 0);

    /// <summary>O que o investimento rendeu e entrou na conta, como juros e proventos.</summary>
    public static readonly OperacaoInvestimento Rendimento = new(nameof(Rendimento), 1);

    /// <summary>O dinheiro investido, que só muda de lugar: a aplicação, o resgate e a compra cancelada.</summary>
    public static readonly OperacaoInvestimento Capital = new(nameof(Capital), 2);

    private OperacaoInvestimento(string name, int value) : base(name, value)
    {
    }
}
