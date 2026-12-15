using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarConta;

public sealed class AdicionarContaValidator : Validator<AdicionarContaRequest>
{
    public AdicionarContaValidator()
    {
        RuleFor(x => x.IdUsuario)
            .MustBeId(IdUsuario.TryFrom);

        RuleFor(x => x.Banco)
            .MustBeSmartEnum(Banco.List);

        RuleFor(x => x.Tipo)
            .MustBeSmartEnum(TipoConta.List);

        RuleFor(x => x.Sufixo)
            .MustBeValueObject(SufixoConta.Criar);
    }
}
