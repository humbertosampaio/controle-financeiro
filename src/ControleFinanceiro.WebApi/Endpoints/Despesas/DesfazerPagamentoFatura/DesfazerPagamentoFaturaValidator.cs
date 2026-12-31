using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Transacoes;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.DesfazerPagamentoFatura;

public sealed class DesfazerPagamentoFaturaValidator : Validator<DesfazerPagamentoFaturaRequest>
{
    public DesfazerPagamentoFaturaValidator()
    {
        RuleFor(x => x.IdTransacao)
            .MustBeId(IdTransacao.TryFrom);
    }
}
