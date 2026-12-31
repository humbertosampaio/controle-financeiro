using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Alterar;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;
using ControleFinanceiro.WebApi.Endpoints.Empresas.ListarMovimentosDoMes;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Empresas;

/// <summary>As empresas e as transações delas, importadas do extrato, compartilhadas pelos testes das empresas.</summary>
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
            api.CriarCliente(idUsuario).PutAsJsonAsync(new Uri($"/api/usuarios/{idUsuario}/empresas/{idEmpresa}", UriKind.Relative), requisicao);

        public async Task AlterarEmpresaComSucessoAsync(Guid idUsuario, Guid idEmpresa, AlterarEmpresaRequest requisicao)
        {
            using HttpResponseMessage resposta = await api.AlterarEmpresaAsync(idUsuario, idEmpresa, requisicao);
            resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        /// <summary>A única empresa gravada, lida do banco.</summary>
        public async Task<Empresa> ObterEmpresaUnicaAsync() =>
            (await api.ObterTodosAsync(db => db.Empresas)).Should().ContainSingle().Subject;

        /// <summary>Cadastra o usuário e a empresa e importa a entrada do extrato como vinda dela.</summary>
        public async Task<TransacaoConta> CadastrarEImportarEntradaEmpresaAsync(
            CadastrarUsuarioRequest cadastro,
            CadastrarEmpresaRequest empresa,
            ExtratoDeTeste extrato)
        {
            LancamentoConta linha = empresa.MontarLinhaComCnpj(extrato.Entrada, extrato.Entrada.Data);
            Guid idUsuario = await api.CadastrarUsuarioAsync(cadastro);
            await api.CadastrarEmpresaAsync(idUsuario, empresa);
            await api.ResponderConexaoAsync(extrato.ComEntrada(linha));
            await api.SincronizarComSucessoAsync(idUsuario);

            return (TransacaoConta)await api.ObterTransacaoAsync(idUsuario, linha);
        }

        public async Task<ListarMovimentosEmpresaDoMesResponse> ListarMovimentosEmpresaComSucessoAsync(Guid idUsuario, MesReferencia mesReferencia)
        {
            using HttpResponseMessage resposta = await api.ListarMovimentosEmpresaAsync(idUsuario, mesReferencia.Mes, mesReferencia.Ano);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK);

            return (await resposta.Content.ReadFromJsonAsync<ListarMovimentosEmpresaDoMesResponse>())!;
        }

        public Task<HttpResponseMessage> ListarMovimentosEmpresaAsync(Guid idUsuario, int mes, int ano) =>
            api.CriarCliente(idUsuario).GetAsync(new Uri($"/api/usuarios/{idUsuario}/empresas/movimentos?ano={ano}&mes={mes}", UriKind.Relative));

        public Task<HttpResponseMessage> RegistrarDevolucaoAporteAsync(Guid idUsuario, Guid idTransacao) =>
            api.CriarCliente(idUsuario).PutAsync(MontarRotaDevolucaoAporte(idUsuario, idTransacao), content: null);

        public async Task RegistrarDevolucaoAporteComSucessoAsync(Transacao transacao)
        {
            using HttpResponseMessage resposta = await api.RegistrarDevolucaoAporteAsync(transacao.IdUsuario.Value, transacao.Id.Value);
            resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        public Task<HttpResponseMessage> DesfazerDevolucaoAporteAsync(Guid idUsuario, Guid idTransacao) =>
            api.CriarCliente(idUsuario).DeleteAsync(MontarRotaDevolucaoAporte(idUsuario, idTransacao));
    }

    private static Uri MontarRotaDevolucaoAporte(Guid idUsuario, Guid idTransacao) =>
        new($"/api/usuarios/{idUsuario}/empresas/devolucoes-aporte/{idTransacao}", UriKind.Relative);
}
