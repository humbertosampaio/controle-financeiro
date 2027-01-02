using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Despesas.VincularTransacao;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.Tests.Shared.Api.Transferencias;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Transferencias.Refazer;

[Collection(ApiCollection.Nome)]
public sealed class RefazerTransferenciaPropriaEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public RefazerTransferenciaPropriaEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Put_Quando_RepetidoNaDesfeita_Deve_ResponderIgualEGravarAVigente(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        TransferenciaPropria transferencia = await _api.CadastrarETransferirAsync(cadastro, origem, destino);
        await _api.DesfazerTransferenciaComSucessoAsync(transferencia);

        using HttpResponseMessage resposta = await _api.RefazerTransferenciaAsync(transferencia.IdUsuario.Value, transferencia.Id.Value);
        using HttpResponseMessage respostaRepetida = await _api.RefazerTransferenciaAsync(transferencia.IdUsuario.Value, transferencia.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        respostaRepetida.StatusCode.Should().Be(HttpStatusCode.NoContent);
        TransferenciaPropria gravada = (await _api.ObterTransferenciasAsync()).Should().ContainSingle().Subject;
        gravada.Should().Be(transferencia);
        gravada.EhVigente.Should().BeTrue();
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_SaidaPagouDespesa_Deve_RetornarConflitoComOUsoSemRefazer(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        MesReferencia mes)
    {
        TransferenciaPropria transferencia = await _api.CadastrarETransferirAsync(cadastro, origem, destino);
        Guid idUsuario = transferencia.IdUsuario.Value;
        await _api.DesfazerTransferenciaComSucessoAsync(transferencia);
        DespesaSimples despesa = await _api.GravarPrevistaSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
        await _api.VincularComSucessoAsync(idUsuario, despesa, transferencia.IdSaida);

        using HttpResponseMessage resposta = await _api.RefazerTransferenciaAsync(idUsuario, transferencia.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransferenciaPropria");
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("paga uma despesa");
        (await _api.ObterTransferenciasAsync()).Should().ContainSingle().Which.FoiDesfeita.Should().BeTrue();
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_SaidaEmOutraTransferenciaVigente_Deve_RetornarConflitoComOUsoSemRefazer(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        TransferenciaPropria transferencia = await _api.CadastrarETransferirAsync(cadastro, origem, destino);
        Guid idUsuario = transferencia.IdUsuario.Value;
        await _api.DesfazerTransferenciaComSucessoAsync(transferencia);
        LancamentoConta saida = origem.MontarSaidaTransferencia(destino);
        await _api.ResponderDuasConexoesAsync(
            origem.ComSaida(saida),
            destino.ComEntradas(
                origem.MontarEntradaTransferencia(saida, diasDepois: 0),
                origem.MontarEntradaTransferencia(saida, diasDepois: -1)));
        await _api.SincronizarEProcessarAsync(idUsuario);

        using HttpResponseMessage resposta = await _api.RefazerTransferenciaAsync(idUsuario, transferencia.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransferenciaPropria");
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("está numa transferência entre contas próprias");
        List<TransferenciaPropria> transferencias = await _api.ObterTransferenciasAsync();
        transferencias.Should().HaveCount(2);
        transferencias.Single(t => t.EhVigente).IdSaida.Should().Be(transferencia.IdSaida);
        transferencias.Single(t => t.FoiDesfeita).Should().Be(transferencia);
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_TransferenciaNaoExiste_Deve_RetornarNaoEncontrado(CadastrarUsuarioRequest cadastro, Guid idTransferenciaPropria)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.RefazerTransferenciaAsync(idUsuario, idTransferenciaPropria);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_DesfeitaDeOutroUsuario_Deve_RetornarNaoEncontradoSemRefazer(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        TransferenciaPropria transferenciaOutroUsuario = await _api.CadastrarETransferirAsync(outroCadastro, origem, destino);
        await _api.DesfazerTransferenciaComSucessoAsync(transferenciaOutroUsuario);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.RefazerTransferenciaAsync(idUsuario, transferenciaOutroUsuario.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.ObterTransferenciasAsync()).Should().ContainSingle().Which.FoiDesfeita.Should().BeTrue();
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.RefazerTransferenciaAsync(idUsuario, Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransferenciaPropria");
    }
}
