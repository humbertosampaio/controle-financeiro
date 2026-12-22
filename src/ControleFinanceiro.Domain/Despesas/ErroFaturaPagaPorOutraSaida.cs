using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// Outra saída já pagou despesas da fatura. Uma saída paga a fatura inteira, então a fatura é paga por uma saída só.
/// </summary>
public sealed class ErroFaturaPagaPorOutraSaida : Erro
{
    public static readonly ErroFaturaPagaPorOutraSaida Instancia = new();

    internal ErroFaturaPagaPorOutraSaida()
        : base("Despesas.FaturaPagaPorOutraSaida", "A fatura já foi paga por outra saída; desfaça esse pagamento antes de trocar.")
    {
    }
}
