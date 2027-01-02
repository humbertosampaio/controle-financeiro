using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.Tests.Shared.Documentos;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Empresas.Cadastrar;

[Collection(ApiCollection.Nome)]
public sealed class CadastrarEmpresaEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public CadastrarEmpresaEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Post_Quando_RequisicaoValida_Deve_GravarAEmpresaDoUsuario(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await CadastrarAsync(idUsuario, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        CadastrarEmpresaResponse? corpo = await resposta.Content.ReadFromJsonAsync<CadastrarEmpresaResponse>();
        Empresa gravada = (await _api.ObterTodosAsync(db => db.Empresas)).Should().ContainSingle().Subject;
        corpo!.Id.Should().Be(gravada.Id);
        gravada.IdUsuario.Should().Be(IdUsuario.From(idUsuario));
        gravada.Cnpj.Should().Be((Cnpj)requisicao.Cnpj);
        gravada.RazaoSocial.Should().Be((TextoObrigatorio)requisicao.RazaoSocial);
        gravada.Aliases.Select(alias => alias.TextoOriginal).Should().Equal(requisicao.Aliases);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_UsuarioJaTemOutraEmpresa_Deve_ManterAsDuas(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest primeiraEmpresa,
        CadastrarEmpresaRequest segundaEmpresa)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idPrimeiraEmpresa = await _api.CadastrarEmpresaAsync(idUsuario, primeiraEmpresa);

        Guid idSegundaEmpresa = await _api.CadastrarEmpresaAsync(idUsuario, segundaEmpresa);

        (await _api.ObterTodosAsync(db => db.Empresas))
            .Select(empresa => (Guid)empresa.Id)
            .Should()
            .BeEquivalentTo([idPrimeiraEmpresa, idSegundaEmpresa]);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_OutroUsuarioTemAMesmaEmpresa_Deve_Gravar(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        CadastrarEmpresaRequest requisicao)
    {
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(outroCadastro);
        await _api.CadastrarEmpresaAsync(idOutroUsuario, requisicao);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        Guid idEmpresa = await _api.CadastrarEmpresaAsync(idUsuario, requisicao);

        (await _api.ObterTodosAsync(db => db.Empresas)).Should().ContainSingle(empresa => empresa.Id == IdEmpresa.From(idEmpresa))
            .Which.IdUsuario.Should().Be(IdUsuario.From(idUsuario));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FilialDeEmpresaCadastrada_Deve_RetornarConflitoNoCnpj(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresaExistente,
        CadastrarEmpresaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.CadastrarEmpresaAsync(idUsuario, empresaExistente);
        string cnpjFilial = ((Cnpj)empresaExistente.Cnpj).MontarFilial();

        using HttpResponseMessage resposta = await CadastrarAsync(idUsuario, requisicao with { Cnpj = cnpjFilial });

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("cnpj");
        (await resposta.Content.ReadAsStringAsync()).Should().NotContainAny(
            [cnpjFilial, empresaExistente.Cnpj, .. empresaExistente.Aliases, .. requisicao.Aliases]);
        (await ContarEmpresasAsync()).Should().Be(1);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_AliasDeOutraEmpresa_Deve_RetornarConflitoNosAliases(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresaExistente,
        CadastrarEmpresaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.CadastrarEmpresaAsync(idUsuario, empresaExistente);

        using HttpResponseMessage resposta = await CadastrarAsync(idUsuario, requisicao with { Aliases = empresaExistente.Aliases });

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("aliases");
        (await resposta.Content.ReadAsStringAsync()).Should().NotContainAny([requisicao.Cnpj, empresaExistente.Cnpj, .. empresaExistente.Aliases]);
        (await ContarEmpresasAsync()).Should().Be(1);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_AliasComONomeDoUsuario_Deve_RetornarNaoProcessavelNosAliases(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await CadastrarAsync(idUsuario, requisicao with { Aliases = [cadastro.Nome] });

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("aliases");
        (await resposta.Content.ReadAsStringAsync()).Should().NotContainAny(requisicao.Cnpj, cadastro.Nome);
        (await ContarEmpresasAsync()).Should().Be(0);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        CadastrarEmpresaRequest invalida = new() { Cnpj = "123", RazaoSocial = " ", Aliases = [" "] };

        using HttpResponseMessage resposta = await CadastrarAsync(idUsuario, invalida);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("cnpj", "razaoSocial", "aliases[0]");
    }

    private Task<HttpResponseMessage> CadastrarAsync(Guid idUsuario, CadastrarEmpresaRequest requisicao)
    {
        return _api.CriarCliente(idUsuario).PostAsJsonAsync(
            new Uri("/api/empresas", UriKind.Relative),
            requisicao);
    }

    private async Task<int> ContarEmpresasAsync() => (await _api.ObterTodosAsync(db => db.Empresas)).Count;
}
