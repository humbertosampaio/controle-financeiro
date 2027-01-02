using ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Importacoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Importacoes;

internal sealed class ImportacaoCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Customizations.Add(new ImportacaoExtratoGenerator());
        fixture.Customizations.Add(new ImportacaoFaturaGenerator());
    }
}
