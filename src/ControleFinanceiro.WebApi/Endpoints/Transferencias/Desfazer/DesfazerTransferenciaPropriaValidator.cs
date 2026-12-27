using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Transferencias.Desfazer;

public sealed class DesfazerTransferenciaPropriaValidator : Validator<DesfazerTransferenciaPropriaRequest>
{
    public DesfazerTransferenciaPropriaValidator()
    {
        RuleFor(x => x.IdUsuario)
            .MustBeId(IdUsuario.TryFrom);

        RuleFor(x => x.IdTransferenciaPropria)
            .MustBeId(IdTransferenciaPropria.TryFrom);
    }
}
