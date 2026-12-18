using FluentValidation;

namespace ControleFinanceiro.Infrastructure.Pluggy.Options;

public sealed class PluggyOptionsValidator : AbstractValidator<PluggyOptions>
{
    public PluggyOptionsValidator()
    {
        RuleFor(opcoes => opcoes.ClientId).NotEmpty();
        RuleFor(opcoes => opcoes.ClientSecret).NotEmpty();
        RuleFor(opcoes => opcoes.Itens).NotEmpty();
        RuleForEach(opcoes => opcoes.Itens).NotEmpty();
        RuleFor(opcoes => opcoes.Url)
            .Must(url => url.IsAbsoluteUri)
            .WithMessage("'{PropertyName}' deve ser um endereço absoluto, como https://api.pluggy.ai.");
    }
}
