using FluentValidation;

namespace ControleFinanceiro.Worker.OpenFinance;

public sealed class SincronizacaoDiariaOptionsValidator : AbstractValidator<SincronizacaoDiariaOptions>
{
    public SincronizacaoDiariaOptionsValidator()
    {
        RuleFor(opcoes => opcoes.IdUsuario).NotEmpty();
        RuleFor(opcoes => opcoes.Intervalo).GreaterThan(TimeSpan.Zero);
    }
}
