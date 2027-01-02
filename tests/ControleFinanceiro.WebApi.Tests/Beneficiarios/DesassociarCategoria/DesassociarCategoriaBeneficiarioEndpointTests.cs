using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Beneficiarios;
using ControleFinanceiro.Tests.Shared.Api.Despesas;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Beneficiarios.DesassociarCategoria;

[Collection(ApiCollection.Nome)]
public sealed class DesassociarCategoriaBeneficiarioEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public DesassociarCategoriaBeneficiarioEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Delete_Quando_BeneficiarioTemCategoria_Deve_DesassociarSemExcluirACategoria(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idBeneficiario = (await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios))[0];
        Guid idCategoria = await _api.ObterIdCategoriaOutrosAsync(idUsuario);
        await _api.AlterarCategoriaBeneficiarioAsync(idUsuario, idBeneficiario, idCategoria);

        using HttpResponseMessage resposta = await DesassociarAsync(idUsuario, idBeneficiario);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _api.ObterBeneficiarioAsync(idBeneficiario)).IdCategoria.Should().BeNull();
        (await _api.ObterTodosAsync(db => db.Categorias)).Should().ContainSingle(c => c.Id == IdCategoriaDespesa.From(idCategoria));
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_Repetido_Deve_ContinuarSemCategoria(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idBeneficiario = (await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios))[0];
        await _api.AlterarCategoriaBeneficiarioAsync(idUsuario, idBeneficiario, await _api.ObterIdCategoriaOutrosAsync(idUsuario));
        using HttpResponseMessage primeiraResposta = await DesassociarAsync(idUsuario, idBeneficiario);
        primeiraResposta.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using HttpResponseMessage segundaResposta = await DesassociarAsync(idUsuario, idBeneficiario);

        segundaResposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _api.ObterBeneficiarioAsync(idBeneficiario)).IdCategoria.Should().BeNull();
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_BeneficiarioDeOutroUsuario_Deve_RetornarNaoEncontradoSemDesassociar(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        CadastrarLoteBeneficiariosRequest beneficiariosOutroUsuario)
    {
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(outroCadastro);
        Guid idBeneficiarioOutroUsuario = (await _api.CadastrarBeneficiariosAsync(idOutroUsuario, beneficiariosOutroUsuario))[0];
        Guid idCategoria = await _api.ObterIdCategoriaOutrosAsync(idOutroUsuario);
        await _api.AlterarCategoriaBeneficiarioAsync(idOutroUsuario, idBeneficiarioOutroUsuario, idCategoria);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await DesassociarAsync(idUsuario, idBeneficiarioOutroUsuario);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.ObterBeneficiarioAsync(idBeneficiarioOutroUsuario)).IdCategoria.Should().Be(IdCategoriaDespesa.From(idCategoria));
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await DesassociarAsync(idUsuario, Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("idBeneficiario");
    }

    private Task<HttpResponseMessage> DesassociarAsync(Guid idUsuario, Guid idBeneficiario)
    {
        return _api.CriarCliente(idUsuario).DeleteAsync(
            new Uri($"/api/beneficiarios/{idBeneficiario}/associacao-categoria", UriKind.Relative));
    }
}
