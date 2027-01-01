using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.Alterar;

namespace ControleFinanceiro.WebApi.Tests.Beneficiarios.Alterar;

/// <summary>
/// Monta o <see cref="AlterarBeneficiarioRequest"/> com um <see cref="TextoObrigatorio"/> do fixture. O id do
/// beneficiário fica de fora: vem da rota, que vence o corpo. A categoria também, porque precisa existir.
/// </summary>
internal sealed class AlterarBeneficiarioRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((TextoObrigatorio nome) => new AlterarBeneficiarioRequest { Nome = nome });
    }
}
