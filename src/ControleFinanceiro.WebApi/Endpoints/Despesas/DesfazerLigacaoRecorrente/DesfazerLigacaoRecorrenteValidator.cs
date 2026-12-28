using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.DesfazerLigacaoRecorrente;

public sealed class DesfazerLigacaoRecorrenteValidator : Validator<DesfazerLigacaoRecorrenteRequest>
{
    public DesfazerLigacaoRecorrenteValidator()
    {
        RuleFor(x => x.IdUsuario)
            .MustBeId(IdUsuario.TryFrom);

        RuleFor(x => x.IdDespesa)
            .MustBeId(IdDespesa.TryFrom);
    }
}
