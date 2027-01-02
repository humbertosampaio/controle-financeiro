using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Empresas;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;
using ControleFinanceiro.WebApi.Endpoints.Empresas.ListarMovimentosDoMes;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Empresas.DesfazerDevolucaoAporte;

[Collection(ApiCollection.Nome)]
public sealed class DesfazerDevolucaoAporteEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public DesfazerDevolucaoAporteEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Delete_Quando_EntradaMarcada_Deve_VoltarARenda(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresa,
        ExtratoDeTeste extrato)
    {
        TransacaoConta entrada = await _api.CadastrarEImportarEntradaEmpresaAsync(cadastro, empresa, extrato);
        await _api.RegistrarDevolucaoAporteComSucessoAsync(entrada);

        using HttpResponseMessage resposta = await _api.DesfazerDevolucaoAporteAsync(entrada.IdUsuario.Value, entrada.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _api.ObterEmpresaUnicaAsync()).DevolucoesAporte.Should().BeEmpty();
        ListarMovimentosEmpresaDoMesResponse movimentos = await _api.ListarMovimentosEmpresaComSucessoAsync(entrada.IdUsuario.Value, entrada.Data);
        movimentos.Movimentos.Should().ContainSingle().Which.Tipo.Should().Be(TipoMovimentoEmpresa.Renda);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_SemMarca_Deve_RetornarSemConteudo(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresa,
        ExtratoDeTeste extrato)
    {
        TransacaoConta entrada = await _api.CadastrarEImportarEntradaEmpresaAsync(cadastro, empresa, extrato);

        using HttpResponseMessage resposta = await _api.DesfazerDevolucaoAporteAsync(entrada.IdUsuario.Value, entrada.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_TransacaoNaoExiste_Deve_RetornarNaoEncontrado(CadastrarUsuarioRequest cadastro, Guid idTransacao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.DesfazerDevolucaoAporteAsync(idUsuario, idTransacao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_TransacaoDeOutroUsuario_Deve_RetornarNaoEncontradoSemDesmarcar(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        CadastrarEmpresaRequest empresa,
        ExtratoDeTeste extrato)
    {
        TransacaoConta entradaOutroUsuario = await _api.CadastrarEImportarEntradaEmpresaAsync(outroCadastro, empresa, extrato);
        await _api.RegistrarDevolucaoAporteComSucessoAsync(entradaOutroUsuario);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.DesfazerDevolucaoAporteAsync(idUsuario, entradaOutroUsuario.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.ObterEmpresaUnicaAsync()).DevolucoesAporte.Should().Equal((DevolucaoAporte)entradaOutroUsuario.Id);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.DesfazerDevolucaoAporteAsync(idUsuario, Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
    }
}
