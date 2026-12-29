using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.WebApi.Endpoints.Despesas;
using ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;

namespace ControleFinanceiro.WebApi.Tests.Despesas.AlterarRecorrente;

/// <summary>
/// Monta o <see cref="AlterarDespesaRecorrenteRequest"/> com a margem e o início de uma
/// <see cref="DespesaRecorrente"/> do fixture. Os ids ficam de fora: vêm da rota, que vence o corpo.
/// </summary>
internal sealed class AlterarDespesaRecorrenteRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((DespesaRecorrente despesaRecorrente) => new AlterarDespesaRecorrenteRequest
        {
            MargemValor = despesaRecorrente.MargemValor,
            Inicio = new InicioRecorrenteDto
            {
                Ano = despesaRecorrente.MesInicio.Value.Ano,
                Mes = despesaRecorrente.MesInicio.Value.Mes,
            },
        });
    }
}
