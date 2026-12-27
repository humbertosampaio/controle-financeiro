using FluentValidation;

namespace ControleFinanceiro.Agente.Options;

/// <summary>Sem a <see cref="ServidorMcpOptions.Url"/>, a <see cref="ServidorMcpOptions.CaminhoDll"/> é obrigatória.</summary>
public sealed class ServidorMcpOptionsValidator : AbstractValidator<ServidorMcpOptions>
{
    public ServidorMcpOptionsValidator()
    {
        RuleFor(opcoes => opcoes.CaminhoDll)
            .NotEmpty()
            .When(opcoes => opcoes.Url is null);

        RuleFor(opcoes => opcoes.CaminhoDll)
            .Must(File.Exists)
            .When(opcoes => !string.IsNullOrEmpty(opcoes.CaminhoDll))
            .WithMessage($"'{{PropertyName}}' deve apontar para um arquivo existente: publique o servidor com {ServidorMcpOptions.ComandoPublicacao}.");

        RuleFor(opcoes => opcoes.Url)
            .Null();
    }
}
