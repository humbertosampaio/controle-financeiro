using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Categorias.Alterar;

public sealed class AlterarCategoriaValidator : Validator<AlterarCategoriaRequest>
{
    public AlterarCategoriaValidator()
    {
        RuleFor(x => x.IdUsuario)
            .MustBeId(IdUsuario.TryFrom);

        RuleFor(x => x.IdCategoria)
            .MustBeId(IdCategoriaDespesa.TryFrom);

        RuleFor(x => x.Nome)
            .MustBeTextoObrigatorio();
    }
}
