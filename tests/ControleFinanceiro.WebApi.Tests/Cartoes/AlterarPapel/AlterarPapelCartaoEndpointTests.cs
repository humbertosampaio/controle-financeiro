using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Cartoes.Adicionar;
using ControleFinanceiro.WebApi.Endpoints.Cartoes.AlterarPapel;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Cartoes.AlterarPapel;

[Collection(ApiCollection.Nome)]
public sealed class AlterarPapelCartaoEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public AlterarPapelCartaoEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Put_Quando_RequisicaoValida_Deve_GravarOPapelDoUsuario(
        CadastrarUsuarioRequest cadastro,
        AdicionarCartaoRequest cartao,
        AlterarPapelCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idCartao = await _api.AdicionarCartaoAsync(idUsuario, cartao);
        Cartao original = await LerCartaoAsync(idCartao);

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, idCartao, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        Cartao gravado = await LerCartaoAsync(idCartao);
        gravado.Papel.Should().Be(PapelCartao.FromValue(requisicao.Papel));
        gravado.OrigemPapel.Should().Be(OrigemPapelCartao.Usuario);
        gravado.Should().BeEquivalentTo(original, options => options
            .ComparingByMembers<Cartao>()
            .Excluding(c => c.Papel)
            .Excluding(c => c.EhPrincipal));
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_Principal_Deve_GravarOPrincipalVigenteComoSubstituido(
        CadastrarUsuarioRequest cadastro,
        AdicionarCartaoRequest vigente,
        AdicionarCartaoRequest cartao,
        AlterarPapelCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idVigente = await _api.AdicionarCartaoAsync(idUsuario, vigente with { Papel = PapelCartao.Principal });
        Guid idCartao = await _api.AdicionarCartaoAsync(idUsuario, cartao with { Banco = vigente.Banco, Papel = PapelCartao.Adicional });

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, idCartao, requisicao with { Papel = PapelCartao.Principal });

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await LerCartaoAsync(idCartao)).Papel.Should().Be(PapelCartao.Principal);
        (await LerCartaoAsync(idVigente)).Papel.Should().Be(PapelCartao.Substituido);
    }

    // O EF grava as duas trocas na ordem dos ids, e o cartão mais antigo vira principal antes de o atual deixar de ser.
    [Theory, ApiAutoData]
    public async Task Put_Quando_CartaoMaisAntigoViraPrincipal_Deve_GravarOPrincipalVigenteComoSubstituido(
        CadastrarUsuarioRequest cadastro,
        AdicionarCartaoRequest cartao,
        AdicionarCartaoRequest vigente,
        AlterarPapelCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idCartao = await _api.AdicionarCartaoAsync(idUsuario, cartao with { Papel = PapelCartao.Adicional });
        Guid idVigente = await _api.AdicionarCartaoAsync(idUsuario, vigente with { Banco = cartao.Banco, Papel = PapelCartao.Principal });

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, idCartao, requisicao with { Papel = PapelCartao.Principal });

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await LerCartaoAsync(idCartao)).Papel.Should().Be(PapelCartao.Principal);
        (await LerCartaoAsync(idVigente)).Papel.Should().Be(PapelCartao.Substituido);
    }

    // A exclusion constraint é a rede do banco para duas requisições ao mesmo tempo: o EF grava o papel direto, sem passar
    // pela CartoesUsuario, que recusaria o segundo principal.
    [Theory, ApiAutoData]
    public async Task SaveChangesAsync_Quando_DoisPrincipaisNoMesmoBancoPorForaDoDominio_Deve_Falhar(
        CadastrarUsuarioRequest cadastro,
        AdicionarCartaoRequest vigente,
        AdicionarCartaoRequest cartao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.AdicionarCartaoAsync(idUsuario, vigente with { Papel = PapelCartao.Principal });
        Guid idCartao = await _api.AdicionarCartaoAsync(idUsuario, cartao with { Banco = vigente.Banco, Papel = PapelCartao.Adicional });

        Func<Task> act = () => _api.ConsultarAsync(async db =>
        {
            Cartao adicional = await db.Cartoes
                .IgnoreQueryFilters()
                .SingleAsync(c => c.Id == IdCartao.From(idCartao));
            db.Entry(adicional).Property(c => c.Papel).CurrentValue = PapelCartao.Principal;

            return await db.SaveChangesAsync();
        });

        (await act.Should().ThrowAsync<DbUpdateException>()).Which.InnerException.Should().BeOfType<PostgresException>()
            .Which.ConstraintName.Should().Be("EX_cartoes_principal_banco");
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_CartaoDeOutroUsuario_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        AdicionarCartaoRequest cartaoDoOutro,
        AlterarPapelCartaoRequest requisicao)
    {
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(outroCadastro);
        Guid idCartaoDoOutro = await _api.AdicionarCartaoAsync(idOutroUsuario, cartaoDoOutro);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, idCartaoDoOutro, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await LerCartaoAsync(idCartaoDoOutro)).Papel.Should().Be(PapelCartao.FromValue(cartaoDoOutro.Papel));
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_CartaoNaoExiste_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        Guid idCartao,
        AlterarPapelCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, idCartao, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(
        CadastrarUsuarioRequest cadastro,
        AlterarPapelCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        AlterarPapelCartaoRequest invalida = requisicao with { Papel = -1 };

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, Guid.Empty, invalida);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idCartao", "papel");
    }

    private Task<HttpResponseMessage> AlterarAsync(Guid idUsuario, Guid idCartao, AlterarPapelCartaoRequest requisicao)
    {
        return _api.CriarCliente(idUsuario).PutAsJsonAsync(
            new Uri($"/api/cartoes/{idCartao}/papel", UriKind.Relative),
            requisicao);
    }

    private async Task<Cartao> LerCartaoAsync(Guid idCartao)
    {
        List<Cartao> cartoes = await _api.ObterTodosAsync(db => db.Cartoes);
        return cartoes.Should().ContainSingle(c => c.Id == IdCartao.From(idCartao)).Subject;
    }
}
