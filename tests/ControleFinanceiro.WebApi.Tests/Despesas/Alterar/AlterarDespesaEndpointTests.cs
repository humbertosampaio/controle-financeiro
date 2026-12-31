using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Categorias.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.Alterar;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Despesas.Alterar;

[Collection(ApiCollection.Nome)]
public sealed class AlterarDespesaEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public AlterarDespesaEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Patch_Quando_DespesaDeRecorrente_Deve_RetornarConflitoSemAlterar(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarLoteCategoriasRequest categorias,
        CadastrarDespesaRecorrenteRequest recorrente,
        MesReferencia mes,
        AlterarDespesaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        DespesaSimples despesa = await _api.GravarPrevistaSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
        Guid idCategoria = (await _api.CadastrarCategoriasAsync(idUsuario, categorias))[0];

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, despesa.Id.Value, requisicao with { IdCategoria = idCategoria });

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("idCategoria");
        (await _api.ObterTodosAsync(db => db.Despesas)).Single().IdCategoria.Should().Be(despesa.IdCategoria);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_DespesaParcelada_Deve_TrocarACategoriaSemMudarAsParcelas(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarLoteCategoriasRequest categorias,
        AlterarDespesaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaParcelada original = (await _api.ObterParceladasAsync()).Single();
        Guid idCategoria = (await _api.CadastrarCategoriasAsync(idUsuario, categorias))[0];

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, original.Id.Value, requisicao with { IdCategoria = idCategoria });

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        DespesaParcelada gravada = (await _api.ObterParceladasAsync()).Single();
        gravada.IdCategoria.Should().Be(IdCategoriaDespesa.From(idCategoria));
        gravada.Parcelas.Should().BeEquivalentTo(original.Parcelas);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_DespesaNaoExiste_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteCategoriasRequest categorias,
        AlterarDespesaRequest requisicao,
        Guid idInexistente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idCategoria = (await _api.CadastrarCategoriasAsync(idUsuario, categorias))[0];

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, idInexistente, requisicao with { IdCategoria = idCategoria });

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_PrevistaNaoGravada_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarLoteCategoriasRequest categorias,
        CadastrarDespesaRecorrenteRequest recorrente,
        MesReferencia mes,
        AlterarDespesaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        DespesaSimples prevista = await _api.PreverSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
        Guid idCategoria = (await _api.CadastrarCategoriasAsync(idUsuario, categorias))[0];

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, prevista.Id.Value, requisicao with { IdCategoria = idCategoria });

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_DespesaDeOutroUsuario_Deve_RetornarNaoEncontradoSemAlterar(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        FaturaDeTeste fatura,
        CadastrarLoteCategoriasRequest categorias,
        AlterarDespesaRequest requisicao)
    {
        await _api.CadastrarEImportarFaturaAsync(outroCadastro, fatura);
        DespesaParcelada doOutro = (await _api.ObterParceladasAsync()).Single();
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idCategoria = (await _api.CadastrarCategoriasAsync(idUsuario, categorias))[0];

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, doOutro.Id.Value, requisicao with { IdCategoria = idCategoria });

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.ObterParceladasAsync()).Single().IdCategoria.Should().Be(doOutro.IdCategoria);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_CategoriaNaoExiste_Deve_RetornarNaoEncontradoSemAlterar(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        AlterarDespesaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaParcelada original = (await _api.ObterParceladasAsync()).Single();

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, original.Id.Value, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.ObterParceladasAsync()).Single().IdCategoria.Should().Be(original.IdCategoria);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_CategoriaDeOutroUsuario_Deve_RetornarNaoEncontradoSemAlterar(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        FaturaDeTeste fatura,
        CadastrarLoteCategoriasRequest categoriasDoOutro,
        AlterarDespesaRequest requisicao)
    {
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(outroCadastro);
        Guid idCategoriaDoOutro = (await _api.CadastrarCategoriasAsync(idOutroUsuario, categoriasDoOutro))[0];
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaParcelada original = (await _api.ObterParceladasAsync()).Single();

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, original.Id.Value, requisicao with { IdCategoria = idCategoriaDoOutro });

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.ObterParceladasAsync()).Single().IdCategoria.Should().Be(original.IdCategoria);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, Guid.Empty, new AlterarDespesaRequest { IdCategoria = Guid.Empty });

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idDespesa", "idCategoria");
    }

    private Task<HttpResponseMessage> AlterarAsync(Guid idUsuario, Guid idDespesa, AlterarDespesaRequest requisicao)
    {
        return _api.CriarCliente(idUsuario).PatchAsJsonAsync(
            new Uri($"/api/despesas/{idDespesa}", UriKind.Relative),
            requisicao);
    }
}
