using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Cartoes.AlterarCicloFatura;
using System.Net;

namespace ControleFinanceiro.Tests.Shared.Api.Cartoes.AlterarCicloFatura;

/// <summary>A chamada da rota que corrige o ciclo da fatura do cartão, compartilhada pelos testes.</summary>
public static class CicloFaturaCartaoExtensions
{
    extension(ApiComPostgresFixture api)
    {
        public Task<HttpResponseMessage> AlterarCicloFaturaCartaoAsync(Guid idUsuario, Guid idCartao, AlterarCicloFaturaCartaoRequest requisicao)
        {
            return api.CriarCliente(idUsuario).PutAsJsonAsync(
                new Uri($"/api/cartoes/{idCartao}/ciclo-fatura", UriKind.Relative),
                requisicao);
        }

        public async Task AlterarCicloFaturaCartaoComSucessoAsync(Guid idUsuario, Guid idCartao, AlterarCicloFaturaCartaoRequest requisicao)
        {
            using HttpResponseMessage resposta = await api.AlterarCicloFaturaCartaoAsync(idUsuario, idCartao, requisicao);
            resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        }
    }
}
