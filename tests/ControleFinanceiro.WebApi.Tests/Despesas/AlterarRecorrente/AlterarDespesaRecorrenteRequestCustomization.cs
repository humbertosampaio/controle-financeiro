using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;

namespace ControleFinanceiro.WebApi.Tests.Despesas.AlterarRecorrente;

/// <summary>
/// Monta o <see cref="AlterarDespesaRecorrenteRequest"/> com uma <see cref="MargemValor"/> do fixture. Os ids ficam
/// de fora: vêm da rota, que vence o corpo.
/// </summary>
internal sealed class AlterarDespesaRecorrenteRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((MargemValor margemValor) => new AlterarDespesaRecorrenteRequest { MargemValor = margemValor });
    }
}
