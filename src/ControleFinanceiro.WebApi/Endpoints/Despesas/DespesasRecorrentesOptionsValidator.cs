using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Despesas;
using FluentValidation;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas;

public sealed class DespesasRecorrentesOptionsValidator : AbstractValidator<DespesasRecorrentesOptions>
{
    public DespesasRecorrentesOptionsValidator()
    {
        RuleFor(opcoes => opcoes.MargemValorPadrao)
            .NotNull()
            .MustBeValueObject(MargemValor.Criar);
    }
}
