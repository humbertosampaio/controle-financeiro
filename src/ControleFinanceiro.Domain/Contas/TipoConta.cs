using Ardalis.SmartEnum;

namespace ControleFinanceiro.Domain.Contas;

/// <remarks>
/// Os tipos são os de conta do Open Finance Brasil: depósito à vista (a conta corrente), pagamento pré-paga e
/// poupança.
/// </remarks>
public sealed class TipoConta : SmartEnum<TipoConta>
{
    public static readonly TipoConta ContaCorrente = new(1, "Conta corrente");
    public static readonly TipoConta ContaPagamento = new(2, "Conta de pagamento");
    public static readonly TipoConta ContaPoupanca = new(3, "Conta poupança");

    private TipoConta(int value, string name) : base(name, value)
    {
    }
}
