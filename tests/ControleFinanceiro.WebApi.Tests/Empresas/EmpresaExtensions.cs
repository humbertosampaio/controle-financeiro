using ControleFinanceiro.WebApi.Endpoints.Empresas.Alterar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Empresas;

/// <summary>As empresas pela API, compartilhadas pelos testes das empresas.</summary>
internal static class EmpresaExtensions
{
    extension(ApiComPostgresFixture api)
    {
        public Task<HttpResponseMessage> AlterarEmpresaAsync(Guid idUsuario, Guid idEmpresa, AlterarEmpresaRequest requisicao) =>
            api.Client.PutAsJsonAsync(new Uri($"/api/usuarios/{idUsuario}/empresas/{idEmpresa}", UriKind.Relative), requisicao);
    }
}
