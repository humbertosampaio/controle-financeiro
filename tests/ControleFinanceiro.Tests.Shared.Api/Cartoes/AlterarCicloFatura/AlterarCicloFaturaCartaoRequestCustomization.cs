using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.WebApi.Endpoints.Cartoes.AlterarCicloFatura;

namespace ControleFinanceiro.Tests.Shared.Api.Cartoes.AlterarCicloFatura;

/// <summary>
/// Monta o <see cref="AlterarCicloFaturaCartaoRequest"/> com os dias do fixture, que saem diferentes dos de um
/// cartão pedido no mesmo teste. O id do cartão fica de fora: vem da rota, que
/// vence o corpo.
/// </summary>
public sealed class AlterarCicloFaturaCartaoRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((DiaVencimentoCartao diaVencimento, DiaFechamentoCartao diaFechamento) => new AlterarCicloFaturaCartaoRequest
        {
            DiaVencimento = diaVencimento,
            DiaFechamento = diaFechamento,
        });
    }
}
