using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using FastEndpoints;
using FluentValidation;

namespace ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;

public sealed class CadastrarUsuarioValidator : Validator<CadastrarUsuarioRequest>
{
    public CadastrarUsuarioValidator()
    {
        RuleFor(x => x.Nome)
            .MustBeTextoObrigatorio();

        RuleFor(x => x.RendaBruta)
            .MustBeValueObject(ReaisNaoNegativo.Criar);

        RuleForEach(x => x.DescontosSalariais)
            .ChildRules(desconto =>
            {
                desconto.RuleFor(x => x.Descricao)
                    .MustBeTextoObrigatorio();

                desconto.RuleFor(x => x.Valor)
                    .MustBeValueObject(ReaisNaoNegativo.Criar);
            });
    }
}