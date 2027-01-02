using ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Categorias;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Categorias;

internal sealed class CategoriaDespesaCustomization : ICustomization
{
    public void Customize(IFixture fixture) =>
        fixture.Customizations.Add(new CategoriaDespesaGenerator());
}
