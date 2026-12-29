using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// A despesa recorrente tem despesa gravada antes do início pedido; a primeira delas é do <see cref="PrimeiroMesGravado"/>.
/// </summary>
public sealed class ErroInicioPosteriorDespesaGravada : Erro
{
    public MesReferencia PrimeiroMesGravado { get; }

    internal ErroInicioPosteriorDespesaGravada(MesReferencia primeiroMesGravado)
        : base(
            "DespesasRecorrentes.InicioPosteriorDespesaGravada",
            $"A despesa recorrente já tem despesa em {primeiroMesGravado}: o início não pode ser depois desse mês.")
    {
        PrimeiroMesGravado = primeiroMesGravado;
    }
}
