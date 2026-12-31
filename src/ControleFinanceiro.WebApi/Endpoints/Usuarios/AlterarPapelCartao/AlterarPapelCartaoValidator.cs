using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Cartoes;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Usuarios.AlterarPapelCartao;

public sealed class AlterarPapelCartaoValidator : Validator<AlterarPapelCartaoRequest>
{
    public AlterarPapelCartaoValidator()
    {
        RuleFor(x => x.IdCartao)
            .MustBeId(IdCartao.TryFrom);

        RuleFor(x => x.Papel)
            .MustBeSmartEnum(PapelCartao.List);
    }
}
