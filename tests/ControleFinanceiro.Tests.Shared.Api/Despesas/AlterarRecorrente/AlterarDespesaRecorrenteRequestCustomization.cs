using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.WebApi.Endpoints.Despesas;
using ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;

namespace ControleFinanceiro.Tests.Shared.Api.Despesas.AlterarRecorrente;

/// <summary>
/// Monta o <see cref="AlterarDespesaRecorrenteRequest"/> com o valor, a margem e o início de uma
/// <see cref="DespesaRecorrente"/> do fixture. A categoria fica de fora: precisa existir no banco, e o caso que a troca a
/// informa. O id da recorrente também fica de fora: vem da rota, que vence o corpo.
/// </summary>
public sealed class AlterarDespesaRecorrenteRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((DespesaRecorrente despesaRecorrente) => new AlterarDespesaRecorrenteRequest
        {
            Valor = despesaRecorrente.Valor,
            MargemValor = despesaRecorrente.MargemValor,
            Inicio = new InicioRecorrenteDto
            {
                Ano = despesaRecorrente.MesInicio.Value.Ano,
                Mes = despesaRecorrente.MesInicio.Value.Mes,
            },
        });
    }
}
