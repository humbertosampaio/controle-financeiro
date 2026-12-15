using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Beneficiarios.ListarPendencias;

public sealed class ListarPendenciasBeneficiarioValidator : Validator<ListarPendenciasBeneficiarioRequest>
{
    public ListarPendenciasBeneficiarioValidator()
    {
        RuleFor(x => x.IdUsuario)
            .MustBeId(IdUsuario.TryFrom);
    }
}
