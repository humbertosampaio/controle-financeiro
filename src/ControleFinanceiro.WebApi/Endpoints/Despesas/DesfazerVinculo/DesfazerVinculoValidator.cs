using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Transacoes;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.DesfazerVinculo;

public sealed class DesfazerVinculoValidator : Validator<DesfazerVinculoRequest>
{
    public DesfazerVinculoValidator()
    {
        RuleFor(x => x.IdDespesa)
            .MustBeId(IdDespesa.TryFrom);

        RuleFor(x => x.IdTransacao)
            .MustBeId(IdTransacao.TryFrom);
    }
}
