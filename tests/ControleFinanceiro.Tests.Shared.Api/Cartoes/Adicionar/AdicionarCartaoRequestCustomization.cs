using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.WebApi.Endpoints.Cartoes.Adicionar;

namespace ControleFinanceiro.Tests.Shared.Api.Cartoes.Adicionar;

/// <summary>
/// Monta o <see cref="AdicionarCartaoRequest"/> a partir de um <see cref="Cartao"/> do fixture. Com
/// <c>[Frozen] Cartao</c> no teste, a requisição sai do mesmo cartão que o teste espera encontrar no banco.
/// </summary>
public sealed class AdicionarCartaoRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((Cartao cartao) => new AdicionarCartaoRequest
        {
            Banco = cartao.Banco,
            Sufixo = cartao.Sufixo,
            DiaVencimento = cartao.CicloFatura.DiaVencimento,
            DiaFechamento = cartao.CicloFatura.DiaFechamento,
            Papel = cartao.Papel,
        });
    }
}
