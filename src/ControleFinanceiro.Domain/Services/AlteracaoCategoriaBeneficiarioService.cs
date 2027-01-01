using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>Define ou troca a categoria de um beneficiário.</summary>
public static class AlteracaoCategoriaBeneficiarioService
{
    /// <exception cref="ArgumentException">Quando a categoria é de outro usuário: é bug de quem chama.</exception>
    public static void Alterar(Beneficiario beneficiario, CategoriaDespesa categoria)
    {
        categoria.ConferirDono(beneficiario.IdUsuario, nameof(categoria));

        beneficiario.AlterarCategoria(categoria.Id);
    }
}
