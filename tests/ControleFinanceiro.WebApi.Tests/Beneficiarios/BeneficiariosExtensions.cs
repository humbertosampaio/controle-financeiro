using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.Alterar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Beneficiarios;

/// <summary>A alteração do beneficiário pela rota e a leitura dele, compartilhadas pelos testes que partem da categoria dele.</summary>
internal static class BeneficiariosExtensions
{
    extension(ApiComPostgresFixture api)
    {
        /// <summary>Altera o beneficiário pela rota.</summary>
        public Task<HttpResponseMessage> AlterarBeneficiarioAsync(
            Guid idUsuario,
            Guid idBeneficiario,
            AlterarBeneficiarioRequest requisicao)
        {
            return api.CriarCliente(idUsuario).PatchAsJsonAsync(
                new Uri($"/api/beneficiarios/{idBeneficiario}", UriKind.Relative),
                requisicao);
        }

        /// <summary>Define ou troca só a categoria do beneficiário pela rota, conferindo o 204.</summary>
        public async Task AlterarCategoriaBeneficiarioAsync(Guid idUsuario, Guid idBeneficiario, Guid idCategoria)
        {
            using HttpResponseMessage resposta = await api.AlterarBeneficiarioAsync(
                idUsuario,
                idBeneficiario,
                new AlterarBeneficiarioRequest { IdCategoria = idCategoria });
            resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        /// <summary>O beneficiário como está no banco.</summary>
        public async Task<Beneficiario> ObterBeneficiarioAsync(Guid idBeneficiario)
        {
            List<Beneficiario> beneficiarios = await api.ObterTodosAsync(db => db.Beneficiarios);
            return beneficiarios.Should().ContainSingle(b => b.Id == IdBeneficiario.From(idBeneficiario)).Subject;
        }
    }
}
