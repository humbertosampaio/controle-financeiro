using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Importacoes.Sincronizar;

public sealed class SincronizarValidator : Validator<SincronizarRequest>
{
    public SincronizarValidator()
    {
        RuleFor(x => x.IdUsuario)
            .MustBeId(IdUsuario.TryFrom);
    }
}
