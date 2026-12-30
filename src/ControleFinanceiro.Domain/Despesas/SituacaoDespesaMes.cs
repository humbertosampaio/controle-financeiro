using Ardalis.SmartEnum;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>A situação da despesa no mês, calculada a cada consulta e nunca gravada.</summary>
public sealed class SituacaoDespesaMes : SmartEnum<SituacaoDespesaMes>
{
    /// <summary>A recorrente prevê a despesa, que ainda não foi gravada, e a fatura do mês, quando é no crédito, ainda não foi importada.</summary>
    public static readonly SituacaoDespesaMes Prevista = new("Prevista", 1);

    /// <summary>
    /// A fatura do mês já foi importada e nenhuma compra cobrou a despesa da recorrente, gravada ou não: ou a compra não
    /// houve, ou virou uma das despesas avulsas, ou ainda espera o vínculo.
    /// </summary>
    public static readonly SituacaoDespesaMes AConferir = new("A conferir", 2);

    /// <summary>As demais despesas gravadas, com ou sem recorrente.</summary>
    public static readonly SituacaoDespesaMes Registrada = new("Registrada", 3);

    private SituacaoDespesaMes(string name, int value) : base(name, value)
    {
    }
}
