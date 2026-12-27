using ControleFinanceiro.Domain.Sugestoes;
using FluentValidation;

namespace ControleFinanceiro.Agente.Options;

public sealed class AgenteOptionsValidator : AbstractValidator<AgenteOptions>
{
    private static readonly string _niveisAceitos =
        string.Join(" ou ", NivelConfianca.List.Where(nivel => nivel.PermiteVinculoAutomatico).Order());

    public AgenteOptionsValidator()
    {
        RuleFor(opcoes => opcoes.Modelo).NotEmpty();
        RuleFor(opcoes => opcoes.MaximoIteracoes).GreaterThan(0);
        RuleFor(opcoes => opcoes.MaximoTokens).GreaterThan(0);

        RuleFor(opcoes => opcoes.LimiarVinculoAutomatico)
            .Must((opcoes, _) => opcoes.ObterLimiarVinculoAutomatico().HasValue)
            .When(opcoes => !string.IsNullOrWhiteSpace(opcoes.LimiarVinculoAutomatico))
            .WithMessage($"'{{PropertyName}}' deve ser {_niveisAceitos}, ou vazio para não vincular sem perguntar.");
    }
}
