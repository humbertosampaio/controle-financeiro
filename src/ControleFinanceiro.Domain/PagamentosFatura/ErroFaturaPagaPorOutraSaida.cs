using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.PagamentosFatura;

/// <summary>
/// Outra saída já pagou a fatura. Uma saída paga a fatura inteira, então a fatura é paga por uma saída só.
/// </summary>
public sealed class ErroFaturaPagaPorOutraSaida : Erro
{
    public static readonly ErroFaturaPagaPorOutraSaida Instancia = new();

    internal ErroFaturaPagaPorOutraSaida()
        : base("PagamentosFatura.FaturaPagaPorOutraSaida", "A fatura já foi paga por outra saída; desfaça esse pagamento antes de trocar.")
    {
    }
}
