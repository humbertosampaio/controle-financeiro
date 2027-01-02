using ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Importacoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Importacoes;

internal sealed class DiferencaTotalFaturaCustomization : ICustomization
{
    public void Customize(IFixture fixture) =>
        fixture.Customizations.Add(new DiferencaTotalFaturaGenerator());
}
