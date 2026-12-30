using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.WebApi.Endpoints.Despesas.GerarDoMes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Despesas.GerarDoMes;

/// <summary>A geração do mês pela rota.</summary>
internal static class GeracaoDespesasDoMesExtensions
{
    extension(ApiComPostgresFixture api)
    {
        public Task<HttpResponseMessage> GerarDoMesAsync(Guid idUsuario, GerarDespesasDoMesRequest requisicao)
        {
            return api.Client.PostAsJsonAsync(
                new Uri($"/api/usuarios/{idUsuario}/despesas/geracoes", UriKind.Relative),
                requisicao);
        }

        public async Task<GerarDespesasDoMesResponse> GerarDoMesComSucessoAsync(Guid idUsuario, MesReferencia mesReferencia)
        {
            using HttpResponseMessage resposta = await api.GerarDoMesAsync(
                idUsuario,
                new GerarDespesasDoMesRequest { Ano = mesReferencia.Ano, Mes = mesReferencia.Mes });
            resposta.StatusCode.Should().Be(HttpStatusCode.OK);

            return (await resposta.Content.ReadFromJsonAsync<GerarDespesasDoMesResponse>())!;
        }
    }
}
