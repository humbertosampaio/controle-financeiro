using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Beneficiarios;
using ControleFinanceiro.Tests.Shared.Api.Despesas;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.Alterar;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Categorias.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Beneficiarios.Alterar;

[Collection(ApiCollection.Nome)]
public sealed class AlterarBeneficiarioEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public AlterarBeneficiarioEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Patch_Quando_ApenasNome_Deve_GravarONovoNomeSemMudarOsAliasesNemACategoria(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        AlterarBeneficiarioRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idBeneficiario = (await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios))[0];
        await _api.AlterarCategoriaBeneficiarioAsync(idUsuario, idBeneficiario, await _api.ObterIdCategoriaOutrosAsync(idUsuario));
        Beneficiario original = await _api.ObterBeneficiarioAsync(idBeneficiario);

        using HttpResponseMessage resposta = await _api.AlterarBeneficiarioAsync(idUsuario, idBeneficiario, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        Beneficiario gravado = await _api.ObterBeneficiarioAsync(idBeneficiario);
        gravado.Nome.Should().Be((TextoObrigatorio)requisicao.Nome);
        gravado.Aliases.Should().Equal(original.Aliases);
        gravado.IdCategoria.Should().Be(original.IdCategoria).And.NotBeNull();
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_ApenasCategoria_Deve_DefinirSemMudarONome(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idBeneficiario = (await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios))[0];
        Guid idCategoria = await _api.ObterIdCategoriaOutrosAsync(idUsuario);

        using HttpResponseMessage resposta = await _api.AlterarBeneficiarioAsync(
            idUsuario,
            idBeneficiario,
            new AlterarBeneficiarioRequest { IdCategoria = idCategoria });

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        Beneficiario gravado = await _api.ObterBeneficiarioAsync(idBeneficiario);
        gravado.IdCategoria.Should().Be(IdCategoriaDespesa.From(idCategoria));
        gravado.Nome.Should().Be((TextoObrigatorio)beneficiarios.Itens[0].Nome);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_BeneficiarioJaTemCategoria_Deve_TrocarACategoriaEONome(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarLoteCategoriasRequest categorias,
        AlterarBeneficiarioRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idBeneficiario = (await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios))[0];
        IReadOnlyList<Guid> idsCategorias = await _api.CadastrarCategoriasAsync(idUsuario, categorias);
        await _api.AlterarCategoriaBeneficiarioAsync(idUsuario, idBeneficiario, idsCategorias[0]);

        using HttpResponseMessage resposta = await _api.AlterarBeneficiarioAsync(
            idUsuario,
            idBeneficiario,
            requisicao with { IdCategoria = idsCategorias[1] });

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        Beneficiario gravado = await _api.ObterBeneficiarioAsync(idBeneficiario);
        gravado.IdCategoria.Should().Be(IdCategoriaDespesa.From(idsCategorias[1]));
        gravado.Nome.Should().Be((TextoObrigatorio)requisicao.Nome);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_CategoriaDeOutroUsuario_Deve_RetornarErroNaCategoriaSemAlterarNada(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        AlterarBeneficiarioRequest requisicao)
    {
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(outroCadastro);
        Guid idCategoriaOutroUsuario = await _api.ObterIdCategoriaOutrosAsync(idOutroUsuario);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idBeneficiario = (await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios))[0];
        Guid idCategoria = await _api.ObterIdCategoriaOutrosAsync(idUsuario);
        await _api.AlterarCategoriaBeneficiarioAsync(idUsuario, idBeneficiario, idCategoria);

        using HttpResponseMessage resposta = await _api.AlterarBeneficiarioAsync(
            idUsuario,
            idBeneficiario,
            requisicao with { IdCategoria = idCategoriaOutroUsuario });

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("idCategoria");
        Beneficiario gravado = await _api.ObterBeneficiarioAsync(idBeneficiario);
        gravado.Nome.Should().Be((TextoObrigatorio)beneficiarios.Itens[0].Nome);
        gravado.IdCategoria.Should().Be(IdCategoriaDespesa.From(idCategoria));
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_BeneficiarioDeOutroUsuario_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        CadastrarLoteBeneficiariosRequest beneficiariosDoOutro,
        AlterarBeneficiarioRequest requisicao)
    {
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(outroCadastro);
        Guid idBeneficiarioDoOutro = (await _api.CadastrarBeneficiariosAsync(idOutroUsuario, beneficiariosDoOutro))[0];
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.AlterarBeneficiarioAsync(idUsuario, idBeneficiarioDoOutro, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.ObterBeneficiarioAsync(idBeneficiarioDoOutro)).Nome.Should().Be((TextoObrigatorio)beneficiariosDoOutro.Itens[0].Nome);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.AlterarBeneficiarioAsync(
            idUsuario,
            Guid.Empty,
            new AlterarBeneficiarioRequest { Nome = " ", IdCategoria = Guid.Empty });

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idBeneficiario", "nome", "idCategoria");
    }
}
