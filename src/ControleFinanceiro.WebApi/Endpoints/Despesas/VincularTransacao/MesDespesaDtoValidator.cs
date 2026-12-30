using ControleFinanceiro.Application.Validation;
using FluentValidation;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.VincularTransacao;

public sealed class MesDespesaDtoValidator : AbstractValidator<MesDespesaDto>
{
    public MesDespesaDtoValidator()
    {
        RuleFor(x => x.Ano)
            .MustBeAno();

        RuleFor(x => x.Mes)
            .MustBeMes();
    }
}
