using ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Contas;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Contas;

internal sealed class ContaBancariaCustomization : ICustomization
{
    public void Customize(IFixture fixture) =>
        fixture.Customizations.Add(new ContaBancariaGenerator());
}
