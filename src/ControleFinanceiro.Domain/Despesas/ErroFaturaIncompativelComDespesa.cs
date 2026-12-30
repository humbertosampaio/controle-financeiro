using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>A compra à vista do cartão veio de uma fatura que vence em outro mês, e não da fatura em que a despesa adiada vence.</summary>
public sealed class ErroFaturaIncompativelComDespesa : Erro
{
    public static readonly ErroFaturaIncompativelComDespesa Instancia = new();

    internal ErroFaturaIncompativelComDespesa()
        : base("Despesas.FaturaIncompativel", "A compra é da fatura de outro mês: a despesa à vista do cartão só é cobrada por uma compra da fatura em que ela vence.")
    {
    }
}
