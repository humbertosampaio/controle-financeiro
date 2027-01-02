using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.WebApi.Endpoints.Cartoes.AlterarPapel;

namespace ControleFinanceiro.Tests.Shared.Api.Cartoes.AlterarPapel;

/// <summary>
/// Monta o <see cref="AlterarPapelCartaoRequest"/> com um papel do fixture. O id do cartão fica de fora: vem da rota,
/// que vence o corpo.
/// </summary>
public sealed class AlterarPapelCartaoRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((PapelCartao papel) => new AlterarPapelCartaoRequest { Papel = papel });
    }
}
