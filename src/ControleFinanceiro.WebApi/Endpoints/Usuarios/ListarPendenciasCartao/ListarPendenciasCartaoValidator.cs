using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Usuarios.ListarPendenciasCartao;

public sealed class ListarPendenciasCartaoValidator : Validator<ListarPendenciasCartaoRequest>
{
    public ListarPendenciasCartaoValidator()
    {
        RuleFor(x => x.IdUsuario)
            .MustBeId(IdUsuario.TryFrom);
    }
}
