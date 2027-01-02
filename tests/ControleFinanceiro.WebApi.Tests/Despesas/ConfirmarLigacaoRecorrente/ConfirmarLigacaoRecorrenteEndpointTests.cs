using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Despesas;
using ControleFinanceiro.Tests.Shared.Api.Despesas.ListarDoMes;
using ControleFinanceiro.Tests.Shared.Api.Despesas.VincularTransacao;
using ControleFinanceiro.Tests.Shared.Api.Eventos;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Despesas;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Despesas.ConfirmarLigacaoRecorrente;

[Collection(ApiCollection.Nome)]
public sealed class ConfirmarLigacaoRecorrenteEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ConfirmarLigacaoRecorrenteEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Post_Quando_CompraEmDuvida_Deve_LigarETrazerNoLugarDaPrevista(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        decimal valorForaMargem = compra.ValorVigente * 2;
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrente, valorForaMargem);
        await _api.ProcessarOutboxAsync();
        (await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista)).IdDespesaRecorrente.Should().BeNull();

        using HttpResponseMessage resposta = await _api.ConfirmarLigacaoRecorrenteAsync(idUsuario, compra.Id.Value, idRecorrente);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await DeveEstarLigadaAsync(idUsuario, fatura, idRecorrente);
        (await _api.ListarDespesasMesAsync(idUsuario, compra.MesReferencia))
            .Should().ContainSingle(d => d.IdDespesaRecorrente == idRecorrente)
            .Which.Id.Should().Be(compra.Id.Value);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_Repetido_Deve_RetornarConflitoEManterALigacao(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrente, compra.ValorVigente);
        using HttpResponseMessage primeiraResposta = await _api.ConfirmarLigacaoRecorrenteAsync(idUsuario, compra.Id.Value, idRecorrente);
        primeiraResposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        int quantidadeDespesas = (await _api.ObterTodosAsync(db => db.Despesas)).Count;

        using HttpResponseMessage resposta = await _api.ConfirmarLigacaoRecorrenteAsync(idUsuario, compra.Id.Value, idRecorrente);

        await DeveRecusarAsync(resposta, HttpStatusCode.Conflict);
        await DeveEstarLigadaAsync(idUsuario, fatura, idRecorrente);
        (await _api.ObterTodosAsync(db => db.Despesas)).Should().HaveCount(quantidadeDespesas);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_LigacaoDesfeita_Deve_LigarDeNovo(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrente, compra.ValorVigente);
        await _api.ProcessarOutboxAsync();
        using HttpResponseMessage respostaDesfazer = await _api.CriarCliente(idUsuario).DeleteAsync(
            new Uri($"/api/despesas/{compra.Id.Value}/recorrente", UriKind.Relative));
        respostaDesfazer.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using HttpResponseMessage resposta = await _api.ConfirmarLigacaoRecorrenteAsync(idUsuario, compra.Id.Value, idRecorrente);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await DeveEstarLigadaAsync(idUsuario, fatura, idRecorrente);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_CompraAnteriorAoInicio_Deve_RetornarConflitoSemLigar(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        MesReferencia mesSeguinte = compra.MesReferencia.Posterior();
        CadastrarDespesaRecorrenteRequest recorrenteMesSeguinte = recorrente with
        {
            Inicio = new InicioRecorrenteDto { Ano = mesSeguinte.Ano, Mes = mesSeguinte.Mes },
        };
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrenteMesSeguinte, compra.ValorVigente);

        using HttpResponseMessage resposta = await _api.ConfirmarLigacaoRecorrenteAsync(idUsuario, compra.Id.Value, idRecorrente);

        await DeveRecusarAsync(resposta, HttpStatusCode.Conflict);
        await DeveEstarSemRecorrenteAsync(idUsuario, fatura);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_PrevistaGravadaSemCobrancaNoMes_Deve_RetornarConflitoSemLigar(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrente, compra.ValorVigente);
        await _api.GravarPrevistaAsync(await _api.PreverAdiadaAsync(idRecorrente, compra.MesReferencia));

        using HttpResponseMessage resposta = await _api.ConfirmarLigacaoRecorrenteAsync(idUsuario, compra.Id.Value, idRecorrente);

        await DeveRecusarAsync(resposta, HttpStatusCode.Conflict);
        await DeveEstarSemRecorrenteAsync(idUsuario, fatura);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_DespesaParcelada_Deve_RetornarEntidadeNaoProcessavel(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        DespesaParcelada parcelada = (await _api.ObterParceladasAsync()).Single();
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrente, compra.ValorVigente);

        using HttpResponseMessage resposta = await _api.ConfirmarLigacaoRecorrenteAsync(idUsuario, parcelada.Id.Value, idRecorrente);

        await DeveRecusarAsync(resposta, HttpStatusCode.UnprocessableEntity);
        (await _api.ObterParceladasAsync()).Single().IdDespesaRecorrente.Should().BeNull();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_DespesaOuRecorrenteNaoExiste_Deve_RetornarNaoEncontradoSemLigar(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente,
        Guid idInexistente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrente, compra.ValorVigente);

        using HttpResponseMessage respostaSemDespesa = await _api.ConfirmarLigacaoRecorrenteAsync(idUsuario, idInexistente, idRecorrente);
        using HttpResponseMessage respostaSemRecorrente = await _api.ConfirmarLigacaoRecorrenteAsync(idUsuario, compra.Id.Value, idInexistente);

        respostaSemDespesa.StatusCode.Should().Be(HttpStatusCode.NotFound);
        respostaSemRecorrente.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await DeveEstarSemRecorrenteAsync(idUsuario, fatura);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_DespesaOuRecorrenteDeOutroUsuario_Deve_RetornarNaoEncontradoSemLigar(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        FaturaDeTeste fatura,
        FaturaDeTeste outraFatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrente, compra.ValorVigente);
        Guid idOutroUsuario = await _api.CadastrarEImportarFaturaAsync(outroCadastro, outraFatura);
        DespesaAdiada compraOutroUsuario = await _api.ObterAdiadaDaCompraAsync(idOutroUsuario, outraFatura.CompraAVista);
        Guid idRecorrenteOutroUsuario = await _api.CadastrarRecorrenteDaCompraAsync(
            idOutroUsuario,
            compraOutroUsuario,
            recorrente,
            compraOutroUsuario.ValorVigente);

        using HttpResponseMessage respostaDespesaOutroUsuario = await _api.ConfirmarLigacaoRecorrenteAsync(idUsuario, compraOutroUsuario.Id.Value, idRecorrente);
        using HttpResponseMessage respostaRecorrenteOutroUsuario = await _api.ConfirmarLigacaoRecorrenteAsync(idUsuario, compra.Id.Value, idRecorrenteOutroUsuario);

        respostaDespesaOutroUsuario.StatusCode.Should().Be(HttpStatusCode.NotFound);
        respostaRecorrenteOutroUsuario.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await DeveEstarSemRecorrenteAsync(idUsuario, fatura);
        await DeveEstarSemRecorrenteAsync(idOutroUsuario, outraFatura);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.ConfirmarLigacaoRecorrenteAsync(idUsuario, Guid.Empty, Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idDespesa", "idDespesaRecorrente");
    }

    private static async Task DeveRecusarAsync(HttpResponseMessage resposta, HttpStatusCode status)
    {
        resposta.StatusCode.Should().Be(status);
        (await resposta.CamposComErroAsync()).Should().Equal("idDespesaRecorrente");
    }

    private async Task DeveEstarLigadaAsync(Guid idUsuario, FaturaDeTeste fatura, Guid idRecorrente)
    {
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        compra.IdDespesaRecorrente.Should().Be(IdDespesaRecorrente.From(idRecorrente));
        compra.LigacaoRecorrente.Should().Be(LigacaoRecorrente.Vigente);
    }

    private async Task DeveEstarSemRecorrenteAsync(Guid idUsuario, FaturaDeTeste fatura)
    {
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        compra.IdDespesaRecorrente.Should().BeNull();
        compra.LigacaoRecorrente.Should().BeNull();
    }
}
