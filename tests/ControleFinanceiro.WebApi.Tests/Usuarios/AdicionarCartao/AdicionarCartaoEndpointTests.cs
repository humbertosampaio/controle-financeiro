using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarCartao;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Usuarios.AdicionarCartao;

[Collection(ApiCollection.Nome)]
public sealed class AdicionarCartaoEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public AdicionarCartaoEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Post_Quando_RequisicaoValida_Deve_GravarOCartaoDoUsuario(
        [Frozen] Cartao esperado,
        CadastrarUsuarioRequest cadastro,
        AdicionarCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await AdicionarAsync(idUsuario, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        AdicionarCartaoResponse? corpo = await resposta.Content.ReadFromJsonAsync<AdicionarCartaoResponse>();
        Cartao gravado = (await _api.ObterTodosAsync(db => db.Cartoes)).Should().ContainSingle().Subject;
        corpo!.Id.Should().Be(gravado.Id);
        gravado.IdUsuario.Should().Be(IdUsuario.From(idUsuario));
        gravado.Banco.Should().BeSameAs(esperado.Banco);
        gravado.CicloFatura.Should().Be(esperado.CicloFatura);
        gravado.OrigemCicloFatura.Should().Be(OrigemCicloFatura.Usuario);
        gravado.Should().BeEquivalentTo(esperado, options => options
            .ComparingByMembers<Cartao>()
            .Excluding(cartao => cartao.Id)
            .Excluding(cartao => cartao.IdUsuario));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_UsuarioJaTemOutroCartao_Deve_ManterOsDoisCartoes(
        CadastrarUsuarioRequest cadastro,
        AdicionarCartaoRequest primeiro,
        AdicionarCartaoRequest segundo)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idPrimeiro = await _api.AdicionarCartaoAsync(idUsuario, primeiro);

        Guid idSegundo = await _api.AdicionarCartaoAsync(idUsuario, segundo);

        (await _api.ObterTodosAsync(db => db.Cartoes)).Select(cartao => (Guid)cartao.Id).Should().BeEquivalentTo([idPrimeiro, idSegundo]);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_PrincipalNoBancoComPrincipalVigente_Deve_GravarOVigenteComoSubstituido(
        CadastrarUsuarioRequest cadastro,
        AdicionarCartaoRequest vigente,
        AdicionarCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idVigente = await _api.AdicionarCartaoAsync(idUsuario, vigente with { Papel = PapelCartao.Principal });

        Guid idCartao = await _api.AdicionarCartaoAsync(idUsuario, requisicao with { Banco = vigente.Banco, Papel = PapelCartao.Principal });

        List<Cartao> cartoes = await _api.ObterTodosAsync(db => db.Cartoes);
        cartoes.Should().ContainSingle(c => c.Id == IdCartao.From(idCartao)).Which.Papel.Should().Be(PapelCartao.Principal);
        cartoes.Should().ContainSingle(c => c.Id == IdCartao.From(idVigente)).Which.Papel.Should().Be(PapelCartao.Substituido);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_OutroUsuarioTemOMesmoCartao_Deve_Gravar(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        AdicionarCartaoRequest requisicao)
    {
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(outroCadastro);
        await _api.AdicionarCartaoAsync(idOutroUsuario, requisicao);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        Guid idCartao = await _api.AdicionarCartaoAsync(idUsuario, requisicao);

        List<Cartao> cartoes = await _api.ObterTodosAsync(db => db.Cartoes);
        cartoes.Should().HaveCount(2);
        cartoes.Should().ContainSingle(cartao => cartao.Id == IdCartao.From(idCartao))
            .Which.IdUsuario.Should().Be(IdUsuario.From(idUsuario));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SufixoRepetidoNoMesmoBanco_Deve_RetornarConflitoNoSufixo(
        CadastrarUsuarioRequest cadastro,
        AdicionarCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.AdicionarCartaoAsync(idUsuario, requisicao);

        using HttpResponseMessage resposta = await AdicionarAsync(idUsuario, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("sufixo");
        (await ContarCartoesAsync()).Should().Be(1);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_UsuarioNaoExiste_Deve_RetornarNaoEncontrado(
        Guid idUsuario,
        AdicionarCartaoRequest requisicao)
    {
        using HttpResponseMessage resposta = await AdicionarAsync(idUsuario, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ContarCartoesAsync()).Should().Be(0);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(AdicionarCartaoRequest requisicao)
    {
        AdicionarCartaoRequest invalida = requisicao with { Banco = "999", Sufixo = "12a4", DiaVencimento = 0, DiaFechamento = 32, Papel = -1 };

        using HttpResponseMessage resposta = await AdicionarAsync(Guid.Empty, invalida);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idUsuario", "banco", "sufixo", "diaVencimento", "diaFechamento", "papel");
        (await ContarCartoesAsync()).Should().Be(0);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SemDiaFechamento_Deve_RetornarErroNoDiaFechamento(
        CadastrarUsuarioRequest cadastro,
        AdicionarCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.CriarCliente(idUsuario).PostAsJsonAsync(
            new Uri($"/api/usuarios/{idUsuario}/cartoes", UriKind.Relative),
            new { requisicao.Banco, requisicao.Sufixo, requisicao.DiaVencimento });

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("diaFechamento");
        (await ContarCartoesAsync()).Should().Be(0);
    }

    private Task<HttpResponseMessage> AdicionarAsync(Guid idUsuario, AdicionarCartaoRequest requisicao)
    {
        return _api.CriarCliente(idUsuario).PostAsJsonAsync(
            new Uri($"/api/usuarios/{idUsuario}/cartoes", UriKind.Relative),
            requisicao);
    }

    private async Task<int> ContarCartoesAsync() => (await _api.ObterTodosAsync(db => db.Cartoes)).Count;
}
