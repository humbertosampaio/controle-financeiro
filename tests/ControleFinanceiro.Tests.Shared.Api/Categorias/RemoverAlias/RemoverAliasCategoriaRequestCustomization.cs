using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.WebApi.Endpoints.Categorias.RemoverAlias;

namespace ControleFinanceiro.Tests.Shared.Api.Categorias.RemoverAlias;

/// <summary>
/// Monta o <see cref="RemoverAliasCategoriaRequest"/> com um <see cref="Alias"/> do fixture, que nenhuma categoria tem.
/// O id da categoria fica de fora: vem da rota, que vence o corpo.
/// </summary>
public sealed class RemoverAliasCategoriaRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((Alias alias) => new RemoverAliasCategoriaRequest { Alias = alias.TextoOriginal });
    }
}
