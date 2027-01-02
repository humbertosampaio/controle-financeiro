using ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Importacoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Importacoes;

internal sealed class FaturaOpenFinanceCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Customizations.Add(new LancamentoFaturaGenerator());
        fixture.Customizations.Add(new FaturaOpenFinanceGenerator());
    }
}
