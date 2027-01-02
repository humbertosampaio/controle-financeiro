using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Empresas;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Alterar;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Empresas.Alterar;

[Collection(ApiCollection.Nome)]
public sealed class AlterarEmpresaEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public AlterarEmpresaEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Put_Quando_DadosNovos_Deve_SubstituirTudo(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresaExistente,
        AlterarEmpresaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idEmpresa = await _api.CadastrarEmpresaAsync(idUsuario, empresaExistente);

        using HttpResponseMessage resposta = await _api.AlterarEmpresaAsync(idUsuario, idEmpresa, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        Empresa gravada = await LerEmpresaAsync(idEmpresa);
        gravada.Cnpj.Should().Be((Cnpj)requisicao.Cnpj);
        gravada.RazaoSocial.Should().Be((TextoObrigatorio)requisicao.RazaoSocial);
        gravada.Aliases.Select(alias => alias.TextoOriginal).Should().Equal(requisicao.Aliases);
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_MesmoCnpjEAliasNovoJuntoDosProprios_Deve_GravarTodosOsAliases(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresaExistente,
        AlterarEmpresaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idEmpresa = await _api.CadastrarEmpresaAsync(idUsuario, empresaExistente);
        string[] aliases = [.. empresaExistente.Aliases, .. requisicao.Aliases];

        using HttpResponseMessage resposta = await _api.AlterarEmpresaAsync(
            idUsuario,
            idEmpresa,
            requisicao with { Cnpj = empresaExistente.Cnpj, Aliases = aliases });

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        Empresa gravada = await LerEmpresaAsync(idEmpresa);
        gravada.Cnpj.Should().Be((Cnpj)empresaExistente.Cnpj);
        gravada.Aliases.Select(alias => alias.TextoOriginal).Should().BeEquivalentTo(aliases);
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_CnpjDeOutraEmpresa_Deve_RetornarConflitoNoCnpj(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresaExistente,
        CadastrarEmpresaRequest outraEmpresa,
        AlterarEmpresaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idEmpresa = await _api.CadastrarEmpresaAsync(idUsuario, empresaExistente);
        await _api.CadastrarEmpresaAsync(idUsuario, outraEmpresa);

        using HttpResponseMessage resposta = await _api.AlterarEmpresaAsync(idUsuario, idEmpresa, requisicao with { Cnpj = outraEmpresa.Cnpj });

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("cnpj");
        (await resposta.Content.ReadAsStringAsync()).Should().NotContainAny([outraEmpresa.Cnpj, .. outraEmpresa.Aliases, .. requisicao.Aliases]);
        (await LerEmpresaAsync(idEmpresa)).Cnpj.Should().Be((Cnpj)empresaExistente.Cnpj);
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_AliasDeOutraEmpresa_Deve_RetornarConflitoNosAliases(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresaExistente,
        CadastrarEmpresaRequest outraEmpresa,
        AlterarEmpresaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idEmpresa = await _api.CadastrarEmpresaAsync(idUsuario, empresaExistente);
        await _api.CadastrarEmpresaAsync(idUsuario, outraEmpresa);

        using HttpResponseMessage resposta = await _api.AlterarEmpresaAsync(idUsuario, idEmpresa, requisicao with { Aliases = outraEmpresa.Aliases });

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("aliases");
        (await resposta.Content.ReadAsStringAsync()).Should().NotContainAny([requisicao.Cnpj, outraEmpresa.Cnpj, .. outraEmpresa.Aliases]);
        Empresa gravada = await LerEmpresaAsync(idEmpresa);
        gravada.Cnpj.Should().Be((Cnpj)empresaExistente.Cnpj);
        gravada.RazaoSocial.Should().Be((TextoObrigatorio)empresaExistente.RazaoSocial);
        gravada.Aliases.Select(alias => alias.TextoOriginal).Should().Equal(empresaExistente.Aliases);
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_AliasComONomeDoUsuario_Deve_RetornarNaoProcessavelNosAliases(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresaExistente,
        AlterarEmpresaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idEmpresa = await _api.CadastrarEmpresaAsync(idUsuario, empresaExistente);

        using HttpResponseMessage resposta = await _api.AlterarEmpresaAsync(idUsuario, idEmpresa, requisicao with { Aliases = [cadastro.Nome] });

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("aliases");
        (await resposta.Content.ReadAsStringAsync()).Should().NotContainAny(requisicao.Cnpj, cadastro.Nome);
        (await LerEmpresaAsync(idEmpresa)).Aliases.Select(alias => alias.TextoOriginal).Should().Equal(empresaExistente.Aliases);
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_EmpresaDeOutroUsuario_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        CadastrarEmpresaRequest empresaOutroUsuario,
        AlterarEmpresaRequest requisicao)
    {
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(outroCadastro);
        Guid idEmpresaOutroUsuario = await _api.CadastrarEmpresaAsync(idOutroUsuario, empresaOutroUsuario);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.AlterarEmpresaAsync(idUsuario, idEmpresaOutroUsuario, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await LerEmpresaAsync(idEmpresaOutroUsuario)).Cnpj.Should().Be((Cnpj)empresaOutroUsuario.Cnpj);
    }

    [Theory, ApiAutoData]
    public async Task Put_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        AlterarEmpresaRequest invalida = new() { Cnpj = "123", RazaoSocial = " ", Aliases = [" "] };

        using HttpResponseMessage resposta = await _api.AlterarEmpresaAsync(idUsuario, Guid.Empty, invalida);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idEmpresa", "cnpj", "razaoSocial", "aliases[0]");
    }

    private async Task<Empresa> LerEmpresaAsync(Guid idEmpresa)
    {
        List<Empresa> empresas = await _api.ObterTodosAsync(db => db.Empresas);
        return empresas.Should().ContainSingle(empresa => empresa.Id == IdEmpresa.From(idEmpresa)).Subject;
    }
}
