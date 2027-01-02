using ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Transacoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Transacoes;

internal sealed class ParcelaCustomization : ICustomization
{
    public void Customize(IFixture fixture) =>
        fixture.Customizations.Add(new ParcelaGenerator());
}
