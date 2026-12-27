using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Alterar;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;
using ControleFinanceiro.WebApi.Endpoints.Empresas.ListarMovimentosDoMes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Empresas;

/// <summary>As empresas e os movimentos delas, compartilhados pelos testes das empresas.</summary>
internal static class EmpresaExtensions
{
    extension(CadastrarEmpresaRequest empresa)
    {
        /// <summary>A mesma linha na data do caso, com o CNPJ da empresa na descrição.</summary>
        public LancamentoConta MontarLinhaComCnpj(LancamentoConta lancamento, DateOnly data)
        {
            return lancamento
                .NaContaComValor(data, lancamento.Valor)
                .ComTextos((TextoObrigatorio)$"PIX {empresa.Cnpj}", contraparte: null);
        }
    }

    extension(ApiComPostgresFixture api)
    {
        public Task<HttpResponseMessage> AlterarEmpresaAsync(Guid idUsuario, Guid idEmpresa, AlterarEmpresaRequest requisicao) =>
            api.Client.PutAsJsonAsync(new Uri($"/api/usuarios/{idUsuario}/empresas/{idEmpresa}", UriKind.Relative), requisicao);

        public async Task AlterarEmpresaComSucessoAsync(Guid idUsuario, Guid idEmpresa, AlterarEmpresaRequest requisicao)
        {
            using HttpResponseMessage resposta = await api.AlterarEmpresaAsync(idUsuario, idEmpresa, requisicao);
            resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        public async Task<ListarMovimentosEmpresaDoMesResponse> ListarMovimentosEmpresaComSucessoAsync(Guid idUsuario, MesReferencia mesReferencia)
        {
            using HttpResponseMessage resposta = await api.ListarMovimentosEmpresaAsync(idUsuario, mesReferencia.Mes, mesReferencia.Ano);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK);

            return (await resposta.Content.ReadFromJsonAsync<ListarMovimentosEmpresaDoMesResponse>())!;
        }

        public Task<HttpResponseMessage> ListarMovimentosEmpresaAsync(Guid idUsuario, int mes, int ano) =>
            api.Client.GetAsync(new Uri($"/api/usuarios/{idUsuario}/empresas/movimentos?ano={ano}&mes={mes}", UriKind.Relative));
    }
}
