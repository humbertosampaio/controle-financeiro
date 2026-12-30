using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ConfirmarLigacaoRecorrente;

public sealed class ConfirmarLigacaoRecorrenteValidator : Validator<ConfirmarLigacaoRecorrenteRequest>
{
    public ConfirmarLigacaoRecorrenteValidator()
    {
        RuleFor(x => x.IdUsuario)
            .MustBeId(IdUsuario.TryFrom);

        RuleFor(x => x.IdDespesa)
            .MustBeId(IdDespesa.TryFrom);

        RuleFor(x => x.IdDespesaRecorrente)
            .MustBeId(IdDespesaRecorrente.TryFrom);
    }
}
