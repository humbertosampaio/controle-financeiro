using ControleFinanceiro.Domain.Despesas;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Despesas;

/// <summary>Traz qualquer inteiro para uma porcentagem de 0 a 100, com duas casas.</summary>
internal sealed class MargemValorCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((int centesimos) => (MargemValor)(centesimos % 10_001 / 100m));
    }
}
