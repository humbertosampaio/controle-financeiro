using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Cartoes.Eventos;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Infrastructure.Persistence.Outbox;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Cartoes.AlterarCicloFatura;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Cartoes.Adicionar;
using ControleFinanceiro.WebApi.Endpoints.Cartoes.AlterarCicloFatura;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Text.Json;

namespace ControleFinanceiro.WebApi.Tests.Cartoes.AlterarCicloFatura;

[Collection(ApiCollection.Nome)]
public sealed class AlterarCicloFaturaCartaoEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public AlterarCicloFaturaCartaoEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Put_Quando_RequisicaoValida_Deve_GravarOsNovosDias(
        CadastrarUsuarioRequest cadastro,
        AdicionarCartaoRequest cartao,
        AlterarCicloFaturaCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idCartao = await _api.AdicionarCartaoAsync(idUsuario, cartao);
        Cartao original = await LerCartaoAsync(idCartao);

        using HttpResponseMessage resposta = await _api.AlterarCicloFaturaCartaoAsync(idUsuario, idCartao, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        Cartao gravado = await LerCartaoAsync(idCartao);
        gravado.CicloFatura.Should().Be(CicloFatura.Criar((DiaVencimentoCartao)requisicao.DiaVencimento, (DiaFechamentoCartao)requisicao.DiaFechamento));
        gravado.Should().BeEquivalentTo(original, options => options
            .ComparingByMembers<Cartao>()
            .Excluding(c => c.CicloFatura));
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_OutroFinalDaMesmaFatura_Deve_GravarOsNovosDiasNele(
        CadastrarUsuarioRequest cadastro,
        AdicionarCartaoRequest cartao,
        SufixoCartao outroSufixo,
        AlterarCicloFaturaCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idCartao = await _api.AdicionarCartaoAsync(idUsuario, cartao);
        Guid idOutroFinal = await _api.AdicionarCartaoAsync(idUsuario, cartao with { Sufixo = outroSufixo.ToString() });

        using HttpResponseMessage resposta = await _api.AlterarCicloFaturaCartaoAsync(idUsuario, idCartao, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await LerCartaoAsync(idOutroFinal)).CicloFatura.Should().Be(CicloFatura.Criar((DiaVencimentoCartao)requisicao.DiaVencimento, (DiaFechamentoCartao)requisicao.DiaFechamento));
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_CicloMuda_Deve_GravarUmaMensagemPendentePorFinalDaMesmaFatura(
        CadastrarUsuarioRequest cadastro,
        AdicionarCartaoRequest cartao,
        SufixoCartao outroSufixo,
        AlterarCicloFaturaCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idCartao = await _api.AdicionarCartaoAsync(idUsuario, cartao);
        Guid idOutroFinal = await _api.AdicionarCartaoAsync(idUsuario, cartao with { Sufixo = outroSufixo.ToString() });

        using HttpResponseMessage resposta = await _api.AlterarCicloFaturaCartaoAsync(idUsuario, idCartao, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        List<MensagemOutbox> mensagens = await LerMensagensCicloAsync();
        mensagens.Should().AllSatisfy(m => m.FoiProcessada.Should().BeFalse());
        IdUsuario usuario = IdUsuario.From(idUsuario);
        CicloFaturaCartaoAlteradoEvent[] esperados =
        [
            new CicloFaturaCartaoAlteradoEvent(usuario, IdCartao.From(idCartao)),
            new CicloFaturaCartaoAlteradoEvent(usuario, IdCartao.From(idOutroFinal)),
        ];
        mensagens.Select(m => JsonSerializer.Deserialize<CicloFaturaCartaoAlteradoEvent>(m.Conteudo)).Should().BeEquivalentTo(esperados);
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_MesmoCiclo_Deve_NaoGravarMensagem(CadastrarUsuarioRequest cadastro, AdicionarCartaoRequest cartao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idCartao = await _api.AdicionarCartaoAsync(idUsuario, cartao);
        AlterarCicloFaturaCartaoRequest mesmoCiclo = new() { DiaVencimento = cartao.DiaVencimento, DiaFechamento = cartao.DiaFechamento };

        using HttpResponseMessage resposta = await _api.AlterarCicloFaturaCartaoAsync(idUsuario, idCartao, mesmoCiclo);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await LerMensagensCicloAsync()).Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_CartaoDeOutroUsuario_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        AdicionarCartaoRequest cartaoDoOutro,
        AlterarCicloFaturaCartaoRequest requisicao)
    {
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(outroCadastro);
        Guid idCartaoDoOutro = await _api.AdicionarCartaoAsync(idOutroUsuario, cartaoDoOutro);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.AlterarCicloFaturaCartaoAsync(idUsuario, idCartaoDoOutro, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await LerCartaoAsync(idCartaoDoOutro)).CicloFatura.DiaVencimento.Should().Be((DiaVencimentoCartao)cartaoDoOutro.DiaVencimento);
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_CartaoNaoExiste_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        Guid idCartao,
        AlterarCicloFaturaCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.AlterarCicloFaturaCartaoAsync(idUsuario, idCartao, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(
        CadastrarUsuarioRequest cadastro,
        AlterarCicloFaturaCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        AlterarCicloFaturaCartaoRequest invalida = requisicao with { DiaVencimento = 0, DiaFechamento = 32 };

        using HttpResponseMessage resposta = await _api.AlterarCicloFaturaCartaoAsync(idUsuario, Guid.Empty, invalida);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idCartao", "diaVencimento", "diaFechamento");
    }

    private Task<List<MensagemOutbox>> LerMensagensCicloAsync() =>
        _api.ObterTodosAsync(db => db.MensagensOutbox.Where(m => m.Tipo == "ciclo-fatura-cartao-alterado"));

    private async Task<Cartao> LerCartaoAsync(Guid idCartao)
    {
        List<Cartao> cartoes = await _api.ObterTodosAsync(db => db.Cartoes);
        return cartoes.Should().ContainSingle(c => c.Id == IdCartao.From(idCartao)).Subject;
    }
}
