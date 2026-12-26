using ControleFinanceiro.Domain.Sugestoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Shared;

internal sealed class CriteriosSugestaoCustomization : ICustomization
{
    public void Customize(IFixture fixture) => fixture.Register((CriterioSugestao[] criterios) => (CriteriosSugestao)criterios);
}
