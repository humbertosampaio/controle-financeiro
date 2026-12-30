using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;
using FastEndpoints;
using FluentValidation;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;

public sealed class AlterarDespesaRecorrenteValidator : Validator<AlterarDespesaRecorrenteRequest>
{
    /// <summary>O nome que o FastEndpoints dá ao erro que não é de um campo.</summary>
    private const string CampoErrosGerais = "generalErrors";

    public AlterarDespesaRecorrenteValidator()
    {
        RuleFor(x => x.IdUsuario)
            .MustBeId(IdUsuario.TryFrom);

        RuleFor(x => x.IdDespesaRecorrente)
            .MustBeId(IdDespesaRecorrente.TryFrom);

        RuleFor(x => x)
            .Must(x => x.Valor is not null || x.MargemValor is not null || x.IdCategoria is not null || x.Inicio is not null)
            .WithMessage("Informe o valor, a margem de valor, a categoria ou o início da despesa recorrente")
            .OverridePropertyName(CampoErrosGerais);

        RuleFor(x => x.Valor)
            .MustBeValueObject(CriarValorMaiorQueZero);

        RuleFor(x => x.MargemValor)
            .MustBeValueObject(MargemValor.Criar);

        RuleFor(x => x.IdCategoria)
            .MustBeId(IdCategoriaDespesa.TryFrom);

        RuleFor(x => x.Inicio)
            .SetValidator(new InicioRecorrenteDtoValidator()!);
    }

    /// <summary>Compara o valor já arredondado: menos de meio centavo vira zero no <see cref="ReaisNaoNegativo"/>, que o aceita.</summary>
    private static Result<ReaisNaoNegativo> CriarValorMaiorQueZero(decimal valor)
    {
        return ReaisNaoNegativo.Criar(valor)
            .Ensure(v => v != ReaisNaoNegativo.Zero, "O valor da despesa recorrente deve ser maior que zero");
    }
}
