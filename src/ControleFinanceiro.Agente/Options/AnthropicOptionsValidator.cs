using FluentValidation;

namespace ControleFinanceiro.Agente.Options;

public sealed class AnthropicOptionsValidator : AbstractValidator<AnthropicOptions>
{
    public AnthropicOptionsValidator()
    {
        RuleFor(opcoes => opcoes.ApiKey).NotEmpty();
    }
}
