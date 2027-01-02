using ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Beneficiarios;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Beneficiarios;

internal sealed class BeneficiarioCustomization : ICustomization
{
    public void Customize(IFixture fixture) =>
        fixture.Customizations.Add(new BeneficiarioGenerator());
}
