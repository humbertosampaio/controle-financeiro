using ControleFinanceiro.Application.Validation;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;

public sealed class CadastrarUsuarioValidator : Validator<CadastrarUsuarioRequest>
{
    public CadastrarUsuarioValidator()
    {
        RuleFor(x => x.Nome)
            .MustBeTextoObrigatorio();
    }
}