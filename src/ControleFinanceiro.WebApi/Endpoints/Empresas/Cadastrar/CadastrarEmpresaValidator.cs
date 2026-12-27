using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;
using FluentValidation;

namespace ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;

public sealed class CadastrarEmpresaValidator : Validator<CadastrarEmpresaRequest>
{
    public CadastrarEmpresaValidator()
    {
        RuleFor(x => x.IdUsuario)
            .MustBeId(IdUsuario.TryFrom);

        RuleFor(x => x.Cnpj)
            .MustBeValueObject(Cnpj.Criar);

        RuleFor(x => x.RazaoSocial)
            .MustBeTextoObrigatorio();

        RuleFor(x => x.Aliases)
            .NotEmpty();

        RuleForEach(x => x.Aliases)
            .MustBeValueObject(AliasEmpresa.Criar);
    }
}
