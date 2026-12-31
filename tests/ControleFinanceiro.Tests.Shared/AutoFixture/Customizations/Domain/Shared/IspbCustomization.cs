using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Globalization;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Shared;

internal sealed class IspbCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((int numero) =>
            (Ispb)(numero % 100_000_000).ToString("D8", CultureInfo.InvariantCulture));
    }
}
