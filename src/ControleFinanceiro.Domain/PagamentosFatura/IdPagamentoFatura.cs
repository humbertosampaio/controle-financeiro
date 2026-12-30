using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.PagamentosFatura;

[ValueObject]
public readonly partial struct IdPagamentoFatura
{
    private static Validation Validate(Guid input) => Id.Validar(input);
}
