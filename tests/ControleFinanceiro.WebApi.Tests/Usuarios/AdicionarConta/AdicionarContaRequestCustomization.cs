using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarConta;

namespace ControleFinanceiro.WebApi.Tests.Usuarios.AdicionarConta;

/// <summary>
/// Monta o <see cref="AdicionarContaRequest"/> a partir de uma <see cref="ContaBancaria"/> do fixture. Com
/// <c>[Frozen] ContaBancaria</c> no teste, a requisição sai da mesma conta que o teste espera encontrar no banco.
/// O <see cref="AdicionarContaRequest.IdUsuario"/> fica de fora: vem da rota, que vence o corpo.
/// </summary>
internal sealed class AdicionarContaRequestCustomization : ICustomization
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
