using Ardalis.SmartEnum;

namespace ControleFinanceiro.Domain.Despesas;

public sealed class StatusPagamento : SmartEnum<StatusPagamento>
{
    public static readonly StatusPagamento Pendente = new("Pendente", 0);
    public static readonly StatusPagamento Pago = new("Pago", 1);

    /// <summary>A fatura cobrou a despesa ou a parcela, e um estorno integral devolveu a cobrança.</summary>
    public static readonly StatusPagamento Estornado = new("Estornado", 2);

    /// <summary>A parcela que não deveria existir, porque uma anterior da mesma compra foi estornada.</summary>
    public static readonly StatusPagamento Cancelado = new("Cancelado", 3);

    private StatusPagamento(string name, int value) : base(name, value)
    {
    }
}
