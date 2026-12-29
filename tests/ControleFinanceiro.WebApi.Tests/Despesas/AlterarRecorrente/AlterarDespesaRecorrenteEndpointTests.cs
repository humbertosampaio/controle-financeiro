using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Categorias.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas;
using ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.GerarDoMes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Despesas.AlterarRecorrente;

[Collection(ApiCollection.Nome)]
public sealed class AlterarDespesaRecorrenteEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public AlterarDespesaRecorrenteEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Patch_Quando_RequisicaoValida_Deve_MudarTodosOsCamposApenasDaRecorrentePedida(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        CadastrarDespesaRecorrenteRequest outraRecorrente,
        CadastrarLoteCategoriasRequest categorias,
        AlterarDespesaRecorrenteRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idOutros = await _api.ObterIdCategoriaOutrosAsync(idUsuario);
        Guid idBeneficiario = (await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios))[0];
        Guid idRecorrente = await CadastrarNoPixAsync(idUsuario, idBeneficiario, recorrente);
        Guid idOutraRecorrente = await CadastrarNoPixAsync(idUsuario, idBeneficiario, outraRecorrente);
        Guid idCategoria = (await _api.CadastrarCategoriasAsync(idUsuario, categorias))[0];

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, idRecorrente, requisicao with { IdCategoria = idCategoria });

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await ConferirAsync(idRecorrente, requisicao.MargemValor, idCategoria, requisicao.Inicio);
        await ConferirAsync(idOutraRecorrente, outraRecorrente.MargemValor, idOutros, outraRecorrente.Inicio);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_ApenasMargem_Deve_ManterInicio(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        AlterarDespesaRecorrenteRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idBeneficiario = (await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios))[0];
        Guid idRecorrente = await CadastrarNoPixAsync(idUsuario, idBeneficiario, recorrente);

        using HttpResponseMessage resposta = await AlterarAsync(
            idUsuario,
            idRecorrente,
            requisicao with { Inicio = null });

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await ConferirAsync(idRecorrente, requisicao.MargemValor, await _api.ObterIdCategoriaOutrosAsync(idUsuario), recorrente.Inicio);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_ApenasInicio_Deve_ManterMargem(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        AlterarDespesaRecorrenteRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idBeneficiario = (await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios))[0];
        Guid idRecorrente = await CadastrarNoPixAsync(idUsuario, idBeneficiario, recorrente);

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, idRecorrente, requisicao with { MargemValor = null });

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await ConferirAsync(idRecorrente, recorrente.MargemValor, await _api.ObterIdCategoriaOutrosAsync(idUsuario), requisicao.Inicio);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_CategoriaDeOutroUsuario_Deve_RetornarErroNaCategoriaSemAlterarNada(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarLoteCategoriasRequest categoriasOutroUsuario,
        CadastrarDespesaRecorrenteRequest recorrente,
        AlterarDespesaRecorrenteRequest requisicao)
    {
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(outroCadastro);
        Guid idCategoriaOutroUsuario = (await _api.CadastrarCategoriasAsync(idOutroUsuario, categoriasOutroUsuario))[0];
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idBeneficiario = (await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios))[0];
        Guid idRecorrente = await CadastrarNoPixAsync(idUsuario, idBeneficiario, recorrente);

        using HttpResponseMessage resposta = await AlterarAsync(
            idUsuario,
            idRecorrente,
            requisicao with { IdCategoria = idCategoriaOutroUsuario });

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("idCategoria");
        await ConferirAsync(idRecorrente, recorrente.MargemValor, await _api.ObterIdCategoriaOutrosAsync(idUsuario), recorrente.Inicio);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_InicioPosteriorADespesaGravada_Deve_RetornarConflitoSemAlterarNada(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        CadastrarLoteCategoriasRequest categorias,
        AlterarDespesaRecorrenteRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idBeneficiario = (await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios))[0];
        Guid idRecorrente = await CadastrarNoPixAsync(idUsuario, idBeneficiario, recorrente);
        Guid idOutros = await _api.ObterIdCategoriaOutrosAsync(idUsuario);
        Guid idCategoria = (await _api.CadastrarCategoriasAsync(idUsuario, categorias))[0];
        MesReferencia mesGravado = (MesReferencia)(recorrente.Inicio.Mes, recorrente.Inicio.Ano);
        await _api.GerarDoMesComSucessoAsync(idUsuario, mesGravado);
        MesReferencia mesSeguinte = mesGravado.Posterior();

        using HttpResponseMessage resposta = await AlterarAsync(
            idUsuario,
            idRecorrente,
            requisicao with
            {
                IdCategoria = idCategoria,
                Inicio = new InicioRecorrenteDto { Ano = mesSeguinte.Ano, Mes = mesSeguinte.Mes },
            });

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("inicio");
        await ConferirAsync(idRecorrente, recorrente.MargemValor, idOutros, recorrente.Inicio);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_RecorrenteDeOutroUsuario_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrenteOutroUsuario,
        AlterarDespesaRecorrenteRequest requisicao)
    {
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(outroCadastro);
        Guid idBeneficiario = (await _api.CadastrarBeneficiariosAsync(idOutroUsuario, beneficiarios))[0];
        Guid idRecorrenteOutroUsuario = await CadastrarNoPixAsync(idOutroUsuario, idBeneficiario, recorrenteOutroUsuario);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, idRecorrenteOutroUsuario, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await ConferirAsync(
            idRecorrenteOutroUsuario,
            recorrenteOutroUsuario.MargemValor,
            await _api.ObterIdCategoriaOutrosAsync(idOutroUsuario),
            recorrenteOutroUsuario.Inicio);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(AlterarDespesaRecorrenteRequest requisicao)
    {
        using HttpResponseMessage resposta = await AlterarAsync(
            Guid.Empty,
            Guid.Empty,
            requisicao with { MargemValor = 100.01m, IdCategoria = Guid.Empty, Inicio = new InicioRecorrenteDto { Ano = 1969, Mes = 13 } });

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo(
            "idUsuario", "idDespesaRecorrente", "margemValor", "idCategoria", "inicio.ano", "inicio.mes");
    }

    /// <summary>Cadastra a recorrente no Pix, com a categoria Outros do usuário.</summary>
    private async Task<Guid> CadastrarNoPixAsync(Guid idUsuario, Guid idBeneficiario, CadastrarDespesaRecorrenteRequest requisicao)
    {
        Guid idOutros = await _api.ObterIdCategoriaOutrosAsync(idUsuario);

        return await _api.CadastrarDespesaRecorrenteAsync(
            idUsuario,
            requisicao with
            {
                IdBeneficiario = idBeneficiario,
                IdCategoria = idOutros,
                FormaPagamento = FormaPagamento.Pix,
                IdCartao = null,
            });
    }

    private Task<HttpResponseMessage> AlterarAsync(
        Guid idUsuario,
        Guid idDespesaRecorrente,
        AlterarDespesaRecorrenteRequest requisicao)
    {
        return _api.Client.PatchAsJsonAsync(
            new Uri($"/api/usuarios/{idUsuario}/despesas-recorrentes/{idDespesaRecorrente}", UriKind.Relative),
            requisicao);
    }

    private async Task ConferirAsync(Guid idDespesaRecorrente, decimal? margemValor, Guid idCategoria, InicioRecorrenteDto? inicio)
    {
        List<DespesaRecorrente> recorrentes = await _api.ObterTodosAsync(db => db.DespesasRecorrentes);
        DespesaRecorrente recorrente = recorrentes
            .Should()
            .ContainSingle(d => d.Id == IdDespesaRecorrente.From(idDespesaRecorrente))
            .Subject;

        recorrente.MargemValor.Should().Be((MargemValor)margemValor!.Value);
        recorrente.IdCategoria.Should().Be(IdCategoriaDespesa.From(idCategoria));
        recorrente.MesInicio.Should().Be((MesInicioRecorrente)(inicio!.Mes, inicio.Ano));
    }
}
