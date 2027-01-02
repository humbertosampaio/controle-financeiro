using ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Sugestoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Sugestoes;

internal sealed class SugestaoVinculoCustomization : ICustomization
{
    public void Customize(IFixture fixture) =>
        fixture.Customizations.Add(new SugestaoVinculoGenerator());
}
