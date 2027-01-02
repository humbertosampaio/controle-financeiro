using ControleFinanceiro.Domain.Importacoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Importacoes;

internal sealed class ReferenciaOpenFinanceCustomization : ICustomization
{
    public void Customize(IFixture fixture) => fixture.Register((string str) => (ReferenciaOpenFinance)str);
}
