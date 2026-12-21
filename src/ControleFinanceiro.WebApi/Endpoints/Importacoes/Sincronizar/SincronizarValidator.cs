using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;
using FastEndpoints;
using FluentValidation;

namespace ControleFinanceiro.WebApi.Endpoints.Importacoes.Sincronizar;

public sealed class SincronizarValidator : Validator<SincronizarRequest>
{
    public SincronizarValidator()
    {
        RuleFor(x => x.IdUsuario)
            .MustBeId(IdUsuario.TryFrom);

        RuleFor(x => x.Inicio)
            .NotNull()
            .WithMessage("Informe o início do período junto com o fim")
            .When(x => x.Fim is not null);

        RuleFor(x => x.Fim)
            .NotNull()
            .WithMessage("Informe o fim do período junto com o início")
            .When(x => x.Inicio is not null);

        RuleFor(x => x.Inicio)
            .Custom((inicio, context) => Periodo
                .Criar(inicio!.Value, context.InstanceToValidate.Fim!.Value)
                .TapError(erro => context.AddFailure(erro)))
            .When(x => x.Inicio is not null && x.Fim is not null);
    }
}
