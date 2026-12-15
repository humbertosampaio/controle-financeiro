using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// O beneficiário e a categoria de uma compra da fatura, pelos aliases do usuário. Serve às factories que criam despesas
/// da fatura.
/// </summary>
internal static class AliasesResolvidosService
{
    /// <returns>Vazio quando nenhum beneficiário da lista tem o alias: a compra espera o alias para ganhar despesa.</returns>
    public static Maybe<IdBeneficiario> IdBeneficiarioDo(IReadOnlyCollection<Beneficiario> beneficiariosDoUsuario, Alias alias)
    {
        return beneficiariosDoUsuario
            .TryFirst(b => b.PossuiAlias(alias))
            .Map(b => b.Id);
    }

    /// <returns>
    /// Nulo quando o banco não dá categoria à compra ou quando nenhuma categoria da lista tem o alias: a despesa nasce sem
    /// categoria.
    /// </returns>
    public static IdCategoriaDespesa? IdCategoriaDo(IReadOnlyCollection<CategoriaDespesa> categoriasDoUsuario, Alias? alias)
    {
        if (alias is null)
            return null;

        return categoriasDoUsuario.FirstOrDefault(c => c.PossuiAlias(alias))?.Id;
    }
}
