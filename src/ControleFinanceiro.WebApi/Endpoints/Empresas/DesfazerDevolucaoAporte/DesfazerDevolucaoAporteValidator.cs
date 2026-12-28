using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Empresas.DesfazerDevolucaoAporte;

public sealed class DesfazerDevolucaoAporteValidator : Validator<DesfazerDevolucaoAporteRequest>
{
    public DesfazerDevolucaoAporteValidator()
    {
        RuleFor(x => x.IdUsuario)
            .MustBeId(IdUsuario.TryFrom);

        RuleFor(x => x.IdTransacao)
            .MustBeId(IdTransacao.TryFrom);
    }
}
