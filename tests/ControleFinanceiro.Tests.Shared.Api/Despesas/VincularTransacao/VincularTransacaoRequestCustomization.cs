using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.WebApi.Endpoints.Despesas.VincularTransacao;

namespace ControleFinanceiro.Tests.Shared.Api.Despesas.VincularTransacao;

/// <summary>
/// Monta o <see cref="VincularTransacaoRequest"/> com um <see cref="IdTransacao"/> do fixture, que não existe no banco. O
/// id da despesa fica de fora: vem da rota, que vence o corpo.
/// </summary>
public sealed class VincularTransacaoRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((IdTransacao idTransacao, MesReferencia mesDespesa) => new VincularTransacaoRequest
        {
            IdTransacao = idTransacao.Value,
            MesDespesa = new MesDespesaDto { Ano = mesDespesa.Ano, Mes = mesDespesa.Mes },
        });
    }
}
