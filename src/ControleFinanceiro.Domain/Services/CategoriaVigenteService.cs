using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;

namespace ControleFinanceiro.Domain.Services;

/// <summary>Diz a categoria que vale para uma despesa, sem gravá-la.</summary>
public static class CategoriaVigenteService
{
    /// <summary>A própria da despesa ou, sem ela, a do beneficiário; nula quando nenhum dos dois tem.</summary>
    /// <param name="beneficiarios">Todos os beneficiários do usuário.</param>
    /// <exception cref="ArgumentException">Quando os beneficiários são de outro usuário: é bug de quem chama.</exception>
    public static IdCategoriaDespesa? ObterDaDespesa(Despesa despesa, BeneficiariosUsuario beneficiarios)
    {
        beneficiarios.ConferirDono(despesa.IdUsuario, nameof(beneficiarios));

        return despesa.IdCategoria ?? beneficiarios[despesa.IdBeneficiario].IdCategoria;
    }
}
