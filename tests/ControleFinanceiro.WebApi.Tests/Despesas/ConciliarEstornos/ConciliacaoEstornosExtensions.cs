using ControleFinanceiro.WebApi.Endpoints.Despesas.ConciliarEstornos;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Despesas.ConciliarEstornos;

/// <summary>A chamada da rota de conciliação dos estornos, compartilhada pelos testes.</summary>
internal static class ConciliacaoEstornosExtensions
{
    extension(ApiComPostgresFixture api)
    {
        public Task<HttpResponseMessage> ConciliarEstornosAsync(Guid idUsuario)
        {
            return api.CriarCliente(idUsuario).PostAsync(
                new Uri($"/api/usuarios/{idUsuario}/despesas/conciliacoes-estornos", UriKind.Relative),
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
