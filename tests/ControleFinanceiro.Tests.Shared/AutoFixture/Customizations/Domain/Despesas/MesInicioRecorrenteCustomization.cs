using ControleFinanceiro.Domain.Despesas;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Despesas;

/// <summary>
/// Traz qualquer inteiro para um mês dos primeiros 25 anos aceitos, de 1970 a 1994: anterior aos meses que os testes geram,
/// para a recorrente do fixture já ter começado em todos eles.
/// </summary>
internal sealed class MesInicioRecorrenteCustomization : ICustomization
{
    private const int QuantidadeMeses = 25 * 12;

    public void Customize(IFixture fixture)
    {
        fixture.Register((int meses) => (MesInicioRecorrente)MesInicioRecorrente.Minimo.Posterior(meses % QuantidadeMeses));
    }
}
