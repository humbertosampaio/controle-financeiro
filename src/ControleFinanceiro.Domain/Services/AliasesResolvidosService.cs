using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// O beneficiário de uma compra da fatura, pelos aliases do usuário. Serve às factories que criam despesas da fatura e à
/// conciliação das parcelas.
/// </summary>
internal static class AliasesResolvidosService
{
    /// <returns>
    /// Vazio quando a compra não menciona beneficiário ou quando nenhum beneficiário da lista tem o alias: a compra espera o
    /// alias para ganhar despesa ou ser vinculada a uma.
    /// </returns>
    public static Maybe<IdBeneficiario> IdBeneficiarioDo(Alias? alias, IReadOnlyCollection<Beneficiario> beneficiariosDoUsuario)
    {
        if (alias is null)
            return Maybe<IdBeneficiario>.None;

        return beneficiariosDoUsuario
            .TryFirst(b => b.PossuiAlias(alias))
            .Map(b => b.Id);
    }
}
