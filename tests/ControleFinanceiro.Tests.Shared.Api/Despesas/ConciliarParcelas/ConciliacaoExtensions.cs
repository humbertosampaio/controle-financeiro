using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Despesas.ConciliarParcelas;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.Tests.Shared.Api.Despesas.ConciliarParcelas;

/// <summary>A chamada da rota de conciliação, compartilhada pelos testes.</summary>
public static class ConciliacaoExtensions
{
    extension(ApiComPostgresFixture api)
    {
        public Task<HttpResponseMessage> ConciliarAsync(Guid idUsuario)
        {
            return api.CriarCliente(idUsuario).PostAsync(
                new Uri("/api/despesas/conciliacoes", UriKind.Relative),
                content: null);
        }

        public async Task<ConciliarParcelasResponse> ConciliarComSucessoAsync(Guid idUsuario)
        {
            using HttpResponseMessage resposta = await api.ConciliarAsync(idUsuario);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());

            return (await resposta.Content.ReadFromJsonAsync<ConciliarParcelasResponse>())!;
        }
    }
}
