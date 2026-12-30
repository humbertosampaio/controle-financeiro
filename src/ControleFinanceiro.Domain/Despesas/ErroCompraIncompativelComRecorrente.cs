using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// A despesa não é uma compra da recorrente: não é do cartão, não foi cobrada, foi estornada, é de outro beneficiário ou de
/// outra fatura, ou a recorrente não é no crédito.
/// </summary>
public sealed class ErroCompraIncompativelComRecorrente : Erro
{
    public static readonly ErroCompraIncompativelComRecorrente Instancia = new();

    internal ErroCompraIncompativelComRecorrente()
        : base("Despesas.CompraIncompativelComRecorrente", "A despesa não é uma compra dessa despesa recorrente: confira se a compra foi cobrada e não estornada, se o beneficiário e o cartão são os mesmos e se a recorrente é no crédito.")
    {
    }
}
