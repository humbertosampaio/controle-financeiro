using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.WebApi.Endpoints.Contas.Adicionar;

namespace ControleFinanceiro.Tests.Shared.Api.Contas.Adicionar;

/// <summary>
/// Monta o <see cref="AdicionarContaRequest"/> a partir de uma <see cref="ContaBancaria"/> do fixture. Com
/// <c>[Frozen] ContaBancaria</c> no teste, a requisição sai da mesma conta que o teste espera encontrar no banco.
/// </summary>
public sealed class AdicionarContaRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((ContaBancaria conta) => new AdicionarContaRequest
        {
            Banco = conta.Banco,
            Tipo = conta.Tipo,
            Sufixo = conta.Sufixo,
        });
    }
}
