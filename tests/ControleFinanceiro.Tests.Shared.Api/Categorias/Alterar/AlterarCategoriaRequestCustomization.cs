using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.WebApi.Endpoints.Categorias.Alterar;

namespace ControleFinanceiro.Tests.Shared.Api.Categorias.Alterar;

/// <summary>
/// Monta o <see cref="AlterarCategoriaRequest"/> com um <see cref="TextoObrigatorio"/> do fixture. O id da
/// categoria fica de fora: vem da rota, que vence o corpo.
/// </summary>
public sealed class AlterarCategoriaRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((TextoObrigatorio nome) => new AlterarCategoriaRequest { Nome = nome });
    }
}
