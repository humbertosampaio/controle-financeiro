using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;
using FluentValidation;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;

public sealed class AlterarDespesaRecorrenteValidator : Validator<AlterarDespesaRecorrenteRequest>
{
    public AlterarDespesaRecorrenteValidator()
    {
        RuleFor(x => x.IdUsuario)
            .MustBeId(IdUsuario.TryFrom);

        RuleFor(x => x.IdDespesaRecorrente)
            .MustBeId(IdDespesaRecorrente.TryFrom);

        RuleFor(x => x.MargemValor)
            .NotNull()
            .MustBeValueObject(MargemValor.Criar);
    }
}
