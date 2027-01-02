using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Despesas.ConciliarEstornos;
using System.Net;

namespace ControleFinanceiro.Tests.Shared.Api.Despesas.ConciliarEstornos;

/// <summary>A chamada da rota de conciliação dos estornos, compartilhada pelos testes.</summary>
public static class ConciliacaoEstornosExtensions
{
    extension(ApiComPostgresFixture api)
    {
        public Task<HttpResponseMessage> ConciliarEstornosAsync(Guid idUsuario)
        {
            return api.CriarCliente(idUsuario).PostAsync(
                new Uri("/api/despesas/conciliacoes-estornos", UriKind.Relative),
                content: null);
        }

        public async Task<ConciliarEstornosResponse> ConciliarEstornosComSucessoAsync(Guid idUsuario)
        {
            using HttpResponseMessage resposta = await api.ConciliarEstornosAsync(idUsuario);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());

            return (await resposta.Content.ReadFromJsonAsync<ConciliarEstornosResponse>())!;
        }
    }
}
