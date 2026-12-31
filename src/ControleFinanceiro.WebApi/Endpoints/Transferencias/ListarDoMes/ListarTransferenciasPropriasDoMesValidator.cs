using ControleFinanceiro.Application.Validation;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Transferencias.ListarDoMes;

public sealed class ListarTransferenciasPropriasDoMesValidator : Validator<ListarTransferenciasPropriasDoMesRequest>
{
    public ListarTransferenciasPropriasDoMesValidator()
    {
        RuleFor(x => x.Mes)
            .MustBeMes();

        RuleFor(x => x.Ano)
            .MustBeAno();
    }
}
