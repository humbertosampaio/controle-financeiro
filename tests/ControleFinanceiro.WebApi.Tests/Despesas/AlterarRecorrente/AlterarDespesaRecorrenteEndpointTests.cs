using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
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
    public async Task Patch_Quando_RequisicaoValida_Deve_MudarMargemEInicioApenasDaRecorrentePedida(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        CadastrarDespesaRecorrenteRequest outraRecorrente,
        AlterarDespesaRecorrenteRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idBeneficiario = (await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios))[0];
        Guid idRecorrente = await CadastrarNoPixAsync(idUsuario, idBeneficiario, recorrente);
        Guid idOutraRecorrente = await CadastrarNoPixAsync(idUsuario, idBeneficiario, outraRecorrente);

        using HttpResponseMessage resposta = await AlterarAsync(idUsuario, idRecorrente, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await ConferirAsync(idRecorrente, requisicao.MargemValor, requisicao.Inicio);
        await ConferirAsync(idOutraRecorrente, outraRecorrente.MargemValor, outraRecorrente.Inicio);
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
        await ConferirAsync(idRecorrente, requisicao.MargemValor, recorrente.Inicio);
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
        await ConferirAsync(idRecorrente, recorrente.MargemValor, requisicao.Inicio);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_InicioPosteriorADespesaGravada_Deve_RetornarConflitoSemAlterarNada(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        AlterarDespesaRecorrenteRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idBeneficiario = (await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios))[0];
        Guid idRecorrente = await CadastrarNoPixAsync(idUsuario, idBeneficiario, recorrente);
        MesReferencia mesGravado = (MesReferencia)(recorrente.Inicio.Mes, recorrente.Inicio.Ano);
        await _api.GerarDoMesComSucessoAsync(idUsuario, mesGravado);
        MesReferencia mesSeguinte = mesGravado.Posterior();

        using HttpResponseMessage resposta = await AlterarAsync(
            idUsuario,
            idRecorrente,
            requisicao with { Inicio = new InicioRecorrenteDto { Ano = mesSeguinte.Ano, Mes = mesSeguinte.Mes } });

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("inicio");
        await ConferirAsync(idRecorrente, recorrente.MargemValor, recorrente.Inicio);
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
            recorrenteOutroUsuario.Inicio);
    }

    [Theory, ApiAutoData]
    public async Task Patch_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(AlterarDespesaRecorrenteRequest requisicao)
    {
        using HttpResponseMessage resposta = await AlterarAsync(
            Guid.Empty,
            Guid.Empty,
            requisicao with { MargemValor = 100.01m, Inicio = new InicioRecorrenteDto { Ano = 1969, Mes = 13 } });

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo(
            "idUsuario", "idDespesaRecorrente", "margemValor", "inicio.ano", "inicio.mes");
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

    private async Task ConferirAsync(Guid idDespesaRecorrente, decimal? margemValor, InicioRecorrenteDto? inicio)
    {
        List<DespesaRecorrente> recorrentes = await _api.ObterTodosAsync(db => db.DespesasRecorrentes);
        DespesaRecorrente recorrente = recorrentes
            .Should()
            .ContainSingle(d => d.Id == IdDespesaRecorrente.From(idDespesaRecorrente))
            .Subject;

        recorrente.MargemValor.Should().Be((MargemValor)margemValor!.Value);
        recorrente.MesInicio.Should().Be((MesInicioRecorrente)(inicio!.Mes, inicio.Ano));
    }
}
