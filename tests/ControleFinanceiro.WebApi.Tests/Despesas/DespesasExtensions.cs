using ControleFinanceiro.WebApi.Endpoints.Despesas.Alterar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Despesas;

/// <summary>A alteração da despesa pela rota, compartilhada pelos testes que partem da categoria própria dela.</summary>
internal static class DespesasExtensions
{
    extension(ApiComPostgresFixture api)
    {
        /// <summary>Altera a despesa pela rota.</summary>
        public Task<HttpResponseMessage> AlterarDespesaAsync(Guid idUsuario, Guid idDespesa, AlterarDespesaRequest requisicao)
        {
            return api.CriarCliente(idUsuario).PatchAsJsonAsync(
                new Uri($"/api/despesas/{idDespesa}", UriKind.Relative),
                requisicao);
        }

        /// <summary>Troca a categoria própria da despesa pela rota, conferindo o 204.</summary>
        public async Task AlterarCategoriaDespesaAsync(Guid idUsuario, Guid idDespesa, Guid idCategoria)
        {
            using HttpResponseMessage resposta = await api.AlterarDespesaAsync(
                idUsuario,
                idDespesa,
                new AlterarDespesaRequest { IdCategoria = idCategoria });
            resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }
    }
}
