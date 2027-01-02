using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Contas.Adicionar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Contas.Adicionar;

[Collection(ApiCollection.Nome)]
public sealed class AdicionarContaEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public AdicionarContaEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Post_Quando_RequisicaoValida_Deve_GravarAContaDoUsuario(
        [Frozen] ContaBancaria esperada,
        CadastrarUsuarioRequest cadastro,
        AdicionarContaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await AdicionarAsync(idUsuario, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        AdicionarContaResponse? corpo = await resposta.Content.ReadFromJsonAsync<AdicionarContaResponse>();
        ContaBancaria gravada = (await _api.ObterTodosAsync(db => db.Contas)).Should().ContainSingle().Subject;
        corpo!.Id.Should().Be(gravada.Id);
        gravada.IdUsuario.Should().Be(IdUsuario.From(idUsuario));
        gravada.Banco.Should().BeSameAs(esperada.Banco);
        gravada.Tipo.Should().BeSameAs(esperada.Tipo);
        gravada.Sufixo.Should().Be(esperada.Sufixo);
        gravada.Apelido.Should().Be(esperada.Apelido);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_UsuarioJaTemOutraConta_Deve_ManterAsDuasContas(
        CadastrarUsuarioRequest cadastro,
        AdicionarContaRequest primeira,
        AdicionarContaRequest segunda)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idPrimeira = await _api.AdicionarContaAsync(idUsuario, primeira);

        Guid idSegunda = await _api.AdicionarContaAsync(idUsuario, segunda);

        (await _api.ObterTodosAsync(db => db.Contas)).Select(conta => (Guid)conta.Id).Should().BeEquivalentTo([idPrimeira, idSegunda]);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_OutroUsuarioTemAMesmaConta_Deve_Gravar(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        AdicionarContaRequest requisicao)
    {
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(outroCadastro);
        await _api.AdicionarContaAsync(idOutroUsuario, requisicao);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        Guid idConta = await _api.AdicionarContaAsync(idUsuario, requisicao);

        List<ContaBancaria> contas = await _api.ObterTodosAsync(db => db.Contas);
        contas.Should().HaveCount(2);
        contas.Should().ContainSingle(conta => conta.Id == IdConta.From(idConta))
            .Which.IdUsuario.Should().Be(IdUsuario.From(idUsuario));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SufixoRepetidoNoMesmoBanco_Deve_RetornarConflitoNoSufixo(
        CadastrarUsuarioRequest cadastro,
        AdicionarContaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.AdicionarContaAsync(idUsuario, requisicao);

        using HttpResponseMessage resposta = await AdicionarAsync(idUsuario, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("sufixo");
        (await ContarContasAsync()).Should().Be(1);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(
        CadastrarUsuarioRequest cadastro,
        AdicionarContaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        AdicionarContaRequest invalida = requisicao with { Banco = "999", Tipo = 0, Sufixo = "12a4" };

        using HttpResponseMessage resposta = await AdicionarAsync(idUsuario, invalida);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("banco", "tipo", "sufixo");
        (await ContarContasAsync()).Should().Be(0);
    }

    private Task<HttpResponseMessage> AdicionarAsync(Guid idUsuario, AdicionarContaRequest requisicao)
    {
        return _api.CriarCliente(idUsuario).PostAsJsonAsync(
            new Uri("/api/contas", UriKind.Relative),
            requisicao);
    }

    private async Task<int> ContarContasAsync() => (await _api.ObterTodosAsync(db => db.Contas)).Count;
}
