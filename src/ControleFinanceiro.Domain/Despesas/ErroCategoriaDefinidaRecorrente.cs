using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// A despesa é de uma recorrente, que define a categoria de todas as despesas dela: a categoria se troca na recorrente.
/// </summary>
public sealed class ErroCategoriaDefinidaRecorrente : Erro
{
    public static readonly ErroCategoriaDefinidaRecorrente Instancia = new();

    internal ErroCategoriaDefinidaRecorrente()
        : base(
            "Despesas.CategoriaDefinidaRecorrente",
            "A categoria da despesa é a da despesa recorrente dela. Para trocá-la, altere a despesa recorrente.")
    {
    }
}
