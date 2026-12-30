using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ListarComprasCandidatas;

public sealed class ListarComprasCandidatasValidator : Validator<ListarComprasCandidatasRequest>
{
    public ListarComprasCandidatasValidator()
    {
        RuleFor(x => x.IdUsuario)
            .MustBeId(IdUsuario.TryFrom);

        RuleFor(x => x.IdDespesaRecorrente)
            .MustBeId(IdDespesaRecorrente.TryFrom);
    }
}
