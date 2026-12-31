using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Despesas;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ListarComprasCandidatas;

public sealed class ListarComprasCandidatasValidator : Validator<ListarComprasCandidatasRequest>
{
    public ListarComprasCandidatasValidator()
    {
        RuleFor(x => x.IdDespesaRecorrente)
            .MustBeId(IdDespesaRecorrente.TryFrom);
    }
}
