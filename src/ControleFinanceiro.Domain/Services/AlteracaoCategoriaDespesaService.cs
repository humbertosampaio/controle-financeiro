using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Troca a categoria de uma despesa, conferindo que a despesa e a categoria são do mesmo usuário. A da despesa com
/// recorrente se troca na recorrente, pelo <see cref="AlteracaoCategoriaRecorrenteService"/>.
/// </summary>
public static class AlteracaoCategoriaDespesaService
{
    /// <exception cref="ArgumentException">Quando a categoria é de outro usuário: é bug de quem chama.</exception>
    public static UnitResult<Erro> Alterar(Despesa despesa, CategoriaDespesa categoria)
    {
        categoria.ConferirDono(despesa.IdUsuario, nameof(categoria));

        return despesa.AlterarCategoria(categoria.Id);
    }
}
