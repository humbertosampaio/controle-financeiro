using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.RemoverAlias;

namespace ControleFinanceiro.Tests.Shared.Api.Beneficiarios.RemoverAlias;

/// <summary>
/// Monta o <see cref="RemoverAliasBeneficiarioRequest"/> com um <see cref="Alias"/> do fixture, que nenhum beneficiário
/// tem. O id dele fica de fora: vem da rota, que vence o corpo.
/// </summary>
public sealed class RemoverAliasBeneficiarioRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((Alias alias) => new RemoverAliasBeneficiarioRequest { Alias = alias.TextoOriginal });
    }
}
