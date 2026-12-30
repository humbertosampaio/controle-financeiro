using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>A despesa já é de uma recorrente, nascida dela ou ligada a ela, que pode ser a mesma do pedido.</summary>
public sealed class ErroDespesaJaTemRecorrente : Erro
{
    public static readonly ErroDespesaJaTemRecorrente Instancia = new();

    internal ErroDespesaJaTemRecorrente()
        : base("Despesas.JaTemRecorrente", "A despesa já é de uma despesa recorrente.")
    {
    }
}
