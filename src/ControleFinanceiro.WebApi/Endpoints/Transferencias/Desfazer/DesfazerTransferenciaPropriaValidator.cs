using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Transferencias;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Transferencias.Desfazer;

public sealed class DesfazerTransferenciaPropriaValidator : Validator<DesfazerTransferenciaPropriaRequest>
{
    public DesfazerTransferenciaPropriaValidator()
    {
        RuleFor(x => x.IdTransferenciaPropria)
            .MustBeId(IdTransferenciaPropria.TryFrom);
    }
}
