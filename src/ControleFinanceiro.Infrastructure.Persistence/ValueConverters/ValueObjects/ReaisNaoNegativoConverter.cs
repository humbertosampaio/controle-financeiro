using ControleFinanceiro.Domain.Shared.ValueObjects;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ControleFinanceiro.Infrastructure.Persistence.ValueConverters.ValueObjects;

internal sealed class ReaisNaoNegativoConverter : ValueConverter<ReaisNaoNegativo, decimal>
{
    public ReaisNaoNegativoConverter() : base(
        reais => reais.Value,
        valor => (ReaisNaoNegativo)valor)
    {
    }
}
