using ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Despesas;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Despesas;

internal sealed class DespesaRecorrenteCustomization : ICustomization
{
    public void Customize(IFixture fixture) =>
        fixture.Customizations.Add(new DespesaRecorrenteGenerator());
}
