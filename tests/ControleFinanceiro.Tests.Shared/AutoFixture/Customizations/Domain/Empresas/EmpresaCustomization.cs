using ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Empresas;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Empresas;

internal sealed class EmpresaCustomization : ICustomization
{
    public void Customize(IFixture fixture) =>
        fixture.Customizations.Add(new EmpresaGenerator());
}
