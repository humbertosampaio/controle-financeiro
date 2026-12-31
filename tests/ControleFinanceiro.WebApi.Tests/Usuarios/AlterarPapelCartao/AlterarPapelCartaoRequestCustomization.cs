using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.AlterarPapelCartao;

namespace ControleFinanceiro.WebApi.Tests.Usuarios.AlterarPapelCartao;

/// <summary>
/// Monta o <see cref="AlterarPapelCartaoRequest"/> com um papel do fixture. O id do cartão fica de fora: vem da rota,
/// que vence o corpo.
/// </summary>
internal sealed class AlterarPapelCartaoRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((PapelCartao papel) => new AlterarPapelCartaoRequest { Papel = papel });
    }
}
