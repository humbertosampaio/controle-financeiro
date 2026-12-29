using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Troca a categoria de uma despesa recorrente, que é a de todas as despesas dela. As já gravadas a recebem depois, pelo
/// <see cref="Despesas.Eventos.CategoriaRecorrenteAlteradaEvent"/>.
/// </summary>
public static class AlteracaoCategoriaRecorrenteService
{
    /// <exception cref="ArgumentException">Quando a categoria é de outro usuário: é bug de quem chama.</exception>
    public static void Alterar(DespesaRecorrente recorrente, CategoriaDespesa categoria)
    {
        categoria.ConferirDono(recorrente.IdUsuario, nameof(categoria));

        recorrente.AlterarCategoria(categoria.Id);
    }

    /// <summary>
    /// Leva a categoria atual da recorrente às despesas gravadas dela, de qualquer mês, inclusive as pagas. Repetir não muda
    /// nada.
    /// </summary>
    /// <param name="despesasGravadas">Todas as despesas gravadas da recorrente, e só as dela.</param>
    /// <exception cref="ArgumentException">
    /// Quando a lista traz uma despesa de outro usuário ou que não é da recorrente: é bug de quem chama.
    /// </exception>
    public static void AplicarNasDespesas(DespesaRecorrente recorrente, IReadOnlyCollection<DespesaInteira> despesasGravadas)
    {
        despesasGravadas.ConferirRecorrente(recorrente, nameof(despesasGravadas));

        foreach (DespesaInteira despesa in despesasGravadas)
            despesa.AssumirCategoriaRecorrente(recorrente.Id, recorrente.IdCategoria);
    }
}
