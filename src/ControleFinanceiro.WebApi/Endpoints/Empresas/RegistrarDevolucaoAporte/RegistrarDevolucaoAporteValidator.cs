using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Empresas.RegistrarDevolucaoAporte;

public sealed class RegistrarDevolucaoAporteValidator : Validator<RegistrarDevolucaoAporteRequest>
{
    public RegistrarDevolucaoAporteValidator()
    {
        RuleFor(x => x.IdUsuario)
            .MustBeId(IdUsuario.TryFrom);

        RuleFor(x => x.IdTransacao)
            .MustBeId(IdTransacao.TryFrom);
    }
}
