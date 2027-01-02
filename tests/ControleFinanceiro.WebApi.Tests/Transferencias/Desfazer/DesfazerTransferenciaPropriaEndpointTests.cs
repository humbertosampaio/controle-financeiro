using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.Tests.Shared.Api.Transferencias;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Transferencias.Desfazer;

[Collection(ApiCollection.Nome)]
public sealed class DesfazerTransferenciaPropriaEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public DesfazerTransferenciaPropriaEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Delete_Quando_TransferenciaVigente_Deve_GravarADesfeita(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        TransferenciaPropria transferencia = await _api.CadastrarETransferirAsync(cadastro, origem, destino);

        using HttpResponseMessage resposta = await _api.DesfazerTransferenciaAsync(transferencia.IdUsuario.Value, transferencia.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await ConferirUnicaDesfeitaAsync(transferencia);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_ExtratosReimportadosDepois_Deve_NaoRefazerOPar(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        TransferenciaPropria transferencia = await _api.CadastrarETransferirAsync(cadastro, origem, destino);
        await _api.DesfazerTransferenciaComSucessoAsync(transferencia);
        int quantidadeMensagensAntes = (await _api.ObterTodosAsync(db => db.MensagensOutbox)).Count;

        await _api.SincronizarEProcessarAsync(transferencia.IdUsuario.Value);

        // Sem mensagem nova, a identificação não teria rodado de novo, e o teste passaria à toa.
        (await _api.ObterTodosAsync(db => db.MensagensOutbox)).Should().HaveCountGreaterThan(quantidadeMensagensAntes);
        await ConferirUnicaDesfeitaAsync(transferencia);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_TransferenciaJaDesfeita_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        TransferenciaPropria transferencia = await _api.CadastrarETransferirAsync(cadastro, origem, destino);
        await _api.DesfazerTransferenciaComSucessoAsync(transferencia);

        using HttpResponseMessage resposta = await _api.DesfazerTransferenciaAsync(transferencia.IdUsuario.Value, transferencia.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_TransferenciaNaoExiste_Deve_RetornarNaoEncontrado(CadastrarUsuarioRequest cadastro, Guid idTransferenciaPropria)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.DesfazerTransferenciaAsync(idUsuario, idTransferenciaPropria);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_TransferenciaDeOutroUsuario_Deve_RetornarNaoEncontradoSemDesfazer(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        TransferenciaPropria transferenciaOutroUsuario = await _api.CadastrarETransferirAsync(outroCadastro, origem, destino);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.DesfazerTransferenciaAsync(idUsuario, transferenciaOutroUsuario.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.ObterTransferenciasAsync()).Should().ContainSingle().Which.EhVigente.Should().BeTrue();
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.DesfazerTransferenciaAsync(idUsuario, Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransferenciaPropria");
    }

    private async Task ConferirUnicaDesfeitaAsync(TransferenciaPropria transferencia)
    {
        TransferenciaPropria gravada = (await _api.ObterTransferenciasAsync()).Should().ContainSingle().Subject;
        gravada.Should().Be(transferencia);
        gravada.FoiDesfeita.Should().BeTrue();
    }
}
