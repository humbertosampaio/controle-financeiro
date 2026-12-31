using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Tests.Shared.ValueObjects;

public sealed class BancoTests
{
    [Fact]
    public void Ispb_Deve_SerOCodigoDoBancoNoBancoCentral()
    {
        Banco.List.ToDictionary(banco => banco, banco => banco.Ispb).Should().BeEquivalentTo(new Dictionary<Banco, Ispb>
        {
            [Banco.MercadoPago] = (Ispb)"10573521",
            [Banco.C6] = (Ispb)"31872495",
        });
    }
}
