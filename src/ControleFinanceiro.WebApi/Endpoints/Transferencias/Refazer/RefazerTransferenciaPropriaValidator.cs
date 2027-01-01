using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Transferencias;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Transferencias.Refazer;

public sealed class RefazerTransferenciaPropriaValidator : Validator<RefazerTransferenciaPropriaRequest>
{
    public RefazerTransferenciaPropriaValidator()
    {
        RuleFor(x => x.IdTransferenciaPropria)
            .MustBeId(IdTransferenciaPropria.TryFrom);
    }
}
