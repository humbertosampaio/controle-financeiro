using ControleFinanceiro.Application.Validation;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Empresas.ListarMovimentosDoMes;

public sealed class ListarMovimentosEmpresaDoMesValidator : Validator<ListarMovimentosEmpresaDoMesRequest>
{
    public ListarMovimentosEmpresaDoMesValidator()
    {
        RuleFor(x => x.Mes)
            .MustBeMes();

        RuleFor(x => x.Ano)
            .MustBeAno();
    }
}
