using System.Numerics;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations;

/// <summary>
/// Uma customização que permite gerar valores de ponto flutuante com parte fracionária.
/// </summary>
public sealed class StrictFloatingPointCustomization<T> : ICustomization
    where T : struct, IFloatingPoint<T>
{
    public void Customize(IFixture fixture)
    {
        fixture.Customize<T>(c =>
            // A fração é montada em T, e não em double: desde o .NET 11 a conversão de double para decimal
            // é exata, e 0,29 chegaria como 0,28999999999999998...
            c.FromFactory((int inteiro, int fracional) =>
                T.CreateTruncating(inteiro) + T.CreateTruncating(fracional % 100) / T.CreateTruncating(100)));
    }
}
