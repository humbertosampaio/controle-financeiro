using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Beneficiarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Beneficiarios.DesassociarCategoria;

public sealed class DesassociarCategoriaBeneficiarioValidator : Validator<DesassociarCategoriaBeneficiarioRequest>
{
    public DesassociarCategoriaBeneficiarioValidator()
    {
        RuleFor(x => x.IdBeneficiario)
            .MustBeId(IdBeneficiario.TryFrom);
    }
}
