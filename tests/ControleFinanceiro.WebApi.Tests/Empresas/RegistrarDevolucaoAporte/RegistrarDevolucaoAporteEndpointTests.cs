using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Despesas.VincularTransacao;
using ControleFinanceiro.Tests.Shared.Api.Empresas;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;
using ControleFinanceiro.WebApi.Endpoints.Empresas.ListarMovimentosDoMes;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Empresas.RegistrarDevolucaoAporte;

[Collection(ApiCollection.Nome)]
public sealed class RegistrarDevolucaoAporteEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public RegistrarDevolucaoAporteEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Put_Quando_EntradaDaEmpresa_Deve_AparecerComoDevolucaoAporte(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresa,
        ExtratoDeTeste extrato)
    {
        TransacaoConta entrada = await _api.CadastrarEImportarEntradaEmpresaAsync(cadastro, empresa, extrato);

        using HttpResponseMessage resposta = await _api.RegistrarDevolucaoAporteAsync(entrada.IdUsuario.Value, entrada.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await ConferirDevolucaoAporteUnicaAsync(entrada);
        ListarMovimentosEmpresaDoMesResponse movimentos = await _api.ListarMovimentosEmpresaComSucessoAsync(entrada.IdUsuario.Value, entrada.Data);
        movimentos.Movimentos.Should().ContainSingle().Which.Tipo.Should().Be(TipoMovimentoEmpresa.DevolucaoAporte);
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_Repetido_Deve_ManterUmaMarca(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresa,
        ExtratoDeTeste extrato)
    {
        TransacaoConta entrada = await _api.CadastrarEImportarEntradaEmpresaAsync(cadastro, empresa, extrato);
        await _api.RegistrarDevolucaoAporteComSucessoAsync(entrada);

        using HttpResponseMessage resposta = await _api.RegistrarDevolucaoAporteAsync(entrada.IdUsuario.Value, entrada.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await ConferirDevolucaoAporteUnicaAsync(entrada);
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_TransacaoNaoEhEntradaEmpresa_Deve_RetornarErroNaTransacao(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresa,
        ExtratoDeTeste extrato)
    {
        TransacaoConta entrada = await _api.CadastrarEImportarEntradaEmpresaAsync(cadastro, empresa, extrato);
        Transacao saida = await _api.ObterTransacaoAsync(entrada.IdUsuario.Value, extrato.Saida);

        using HttpResponseMessage resposta = await _api.RegistrarDevolucaoAporteAsync(saida.IdUsuario.Value, saida.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
        (await _api.ObterEmpresaUnicaAsync()).DevolucoesAporte.Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_TransacaoNaoExiste_Deve_RetornarNaoEncontrado(CadastrarUsuarioRequest cadastro, Guid idTransacao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.RegistrarDevolucaoAporteAsync(idUsuario, idTransacao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_TransacaoDeOutroUsuario_Deve_RetornarNaoEncontradoSemMarcar(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        CadastrarEmpresaRequest empresa,
        ExtratoDeTeste extrato)
    {
        TransacaoConta entradaOutroUsuario = await _api.CadastrarEImportarEntradaEmpresaAsync(outroCadastro, empresa, extrato);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.RegistrarDevolucaoAporteAsync(idUsuario, entradaOutroUsuario.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.ObterEmpresaUnicaAsync()).DevolucoesAporte.Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.RegistrarDevolucaoAporteAsync(idUsuario, Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
    }

    private async Task ConferirDevolucaoAporteUnicaAsync(TransacaoConta entrada) =>
        (await _api.ObterEmpresaUnicaAsync()).DevolucoesAporte.Should().Equal((DevolucaoAporte)entrada.Id);
}
