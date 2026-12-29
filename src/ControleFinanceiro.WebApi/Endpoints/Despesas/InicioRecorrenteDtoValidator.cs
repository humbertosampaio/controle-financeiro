using ControleFinanceiro.Application.Validation;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using FluentValidation;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas;

public sealed class InicioRecorrenteDtoValidator : AbstractValidator<InicioRecorrenteDto>
{
    public InicioRecorrenteDtoValidator()
    {
        // O limite do início é um janeiro: o ano basta para conferi-lo.
        RuleFor(x => x.Ano)
            .MustBeValueObject(ano => MesReferencia.Criar(mes: 1, ano).Bind(MesInicioRecorrente.Criar));

        RuleFor(x => x.Mes)
            .MustBeMes();
    }
}
