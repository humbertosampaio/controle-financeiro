using ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Cartoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Cartoes;

internal sealed class CartaoCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Customizations.Add(new CicloFaturaGenerator());
        fixture.Customizations.Add(new CartaoGenerator());
    }
}
