using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.WebApi.Endpoints.Despesas.Alterar;

namespace ControleFinanceiro.WebApi.Tests.Despesas.Alterar;

/// <summary>
/// Monta o <see cref="AlterarDespesaRequest"/> com um <see cref="IdCategoriaDespesa"/> do fixture. O id da
/// despesa fica de fora: vem da rota, que vence o corpo.
/// </summary>
internal sealed class AlterarDespesaRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((IdCategoriaDespesa idCategoria) => new AlterarDespesaRequest { IdCategoria = idCategoria.Value });
    }
}
