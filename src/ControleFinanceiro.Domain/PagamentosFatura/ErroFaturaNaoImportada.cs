using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.PagamentosFatura;

/// <summary>
/// Nenhum cartão da fatura tem importação que vence no mês. Costuma ser o mês ou o cartão errado, ou uma fatura que ainda
/// não chegou.
/// </summary>
public sealed class ErroFaturaNaoImportada : Erro
{
    public static readonly ErroFaturaNaoImportada Instancia = new();

    internal ErroFaturaNaoImportada()
        : base("PagamentosFatura.FaturaNaoImportada", "A fatura desse cartão nesse mês ainda não foi importada; confira o cartão e o mês.")
    {
    }
}
