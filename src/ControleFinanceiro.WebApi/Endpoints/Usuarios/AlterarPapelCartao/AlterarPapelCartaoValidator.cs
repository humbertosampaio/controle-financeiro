using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Usuarios.AlterarPapelCartao;

public sealed class AlterarPapelCartaoValidator : Validator<AlterarPapelCartaoRequest>
{
    public AlterarPapelCartaoValidator()
    {
        RuleFor(x => x.IdUsuario)
            .MustBeId(IdUsuario.TryFrom);

        RuleFor(x => x.IdCartao)
            .MustBeId(IdCartao.TryFrom);

        RuleFor(x => x.Papel)
            .MustBeSmartEnum(PapelCartao.List);
    }
}
