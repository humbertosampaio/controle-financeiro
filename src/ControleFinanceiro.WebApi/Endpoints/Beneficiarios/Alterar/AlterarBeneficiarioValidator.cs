using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Categorias;
using FastEndpoints;
using FluentValidation;

namespace ControleFinanceiro.WebApi.Endpoints.Beneficiarios.Alterar;

public sealed class AlterarBeneficiarioValidator : Validator<AlterarBeneficiarioRequest>
{
    public AlterarBeneficiarioValidator()
    {
        RuleFor(x => x.IdBeneficiario)
            .MustBeId(IdBeneficiario.TryFrom);

        RuleFor(x => x)
            .Must(x => x.Nome is not null || x.IdCategoria is not null)
            .WithMessage("Informe o nome ou a categoria do beneficiário")
            .OverridePropertyName(CamposErro.ErrosGerais);

        RuleFor(x => x.Nome)
            .MustBeTextoObrigatorio()
            .When(x => x.Nome is not null);

        RuleFor(x => x.IdCategoria)
            .MustBeId(IdCategoriaDespesa.TryFrom);
    }
}
