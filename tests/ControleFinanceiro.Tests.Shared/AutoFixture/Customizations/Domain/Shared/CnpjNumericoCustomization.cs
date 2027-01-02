using ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Shared;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Shared;

internal sealed class CnpjNumericoCustomization : ICustomization
{
    public void Customize(IFixture fixture) =>
        fixture.Customizations.Add(new CnpjNumericoGenerator());
}
