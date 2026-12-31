using ControleFinanceiro.WebApi.Endpoints.Usuarios.AlterarCicloFaturaCartao;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Usuarios.AlterarCicloFaturaCartao;

/// <summary>A chamada da rota que corrige o ciclo da fatura do cartão, compartilhada pelos testes.</summary>
internal static class CicloFaturaCartaoExtensions
{
    extension(ApiComPostgresFixture api)
    {
        public Task<HttpResponseMessage> AlterarCicloFaturaCartaoAsync(Guid idUsuario, Guid idCartao, AlterarCicloFaturaCartaoRequest requisicao)
        {
            return api.CriarCliente(idUsuario).PutAsJsonAsync(
                new Uri($"/api/usuarios/{idUsuario}/cartoes/{idCartao}/ciclo-fatura", UriKind.Relative),
                requisicao);
        }

        public async Task AlterarCicloFaturaCartaoComSucessoAsync(Guid idUsuario, Guid idCartao, AlterarCicloFaturaCartaoRequest requisicao)
        {
            using HttpResponseMessage resposta = await api.AlterarCicloFaturaCartaoAsync(idUsuario, idCartao, requisicao);
            resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        }
    }
}
