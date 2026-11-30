using FluentValidation;

namespace ControleFinanceiro.Agente.Options;

public sealed class AgenteOptionsValidator : AbstractValidator<AgenteOptions>
{
    public AgenteOptionsValidator()
    {
        RuleFor(opcoes => opcoes.Modelo).NotEmpty();
        RuleFor(opcoes => opcoes.MaximoIteracoes).GreaterThan(0);
        RuleFor(opcoes => opcoes.MaximoTokens).GreaterThan(0);
    }
}
