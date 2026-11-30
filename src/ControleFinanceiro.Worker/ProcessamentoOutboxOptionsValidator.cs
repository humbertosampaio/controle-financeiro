using FluentValidation;

namespace ControleFinanceiro.Worker;

public sealed class ProcessamentoOutboxOptionsValidator : AbstractValidator<ProcessamentoOutboxOptions>
{
    public ProcessamentoOutboxOptionsValidator()
    {
        RuleFor(opcoes => opcoes.Intervalo).GreaterThan(TimeSpan.Zero);
        RuleFor(opcoes => opcoes.FalhasMaximas).GreaterThan(0);
    }
}
