using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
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
            .MustBeValueObject((decimal valor) => ReaisPositivo.Criar(valor));

        RuleFor(x => x.MargemValor)
            .MustBeValueObject(MargemValor.Criar);

        RuleFor(x => x.IdCategoria)
            .MustBeId(IdCategoriaDespesa.TryFrom);

        RuleFor(x => x.Inicio)
            .SetValidator(new InicioRecorrenteDtoValidator()!);
    }
}
