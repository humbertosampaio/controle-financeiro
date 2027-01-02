using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Despesas.Eventos;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Despesas;
using ControleFinanceiro.Tests.Shared.Api.Despesas.VincularTransacao;
using ControleFinanceiro.Tests.Shared.Api.Eventos;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Despesas.DesfazerLigacaoRecorrente;

[Collection(ApiCollection.Nome)]
public sealed class DesfazerLigacaoRecorrenteEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public DesfazerLigacaoRecorrenteEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Delete_Quando_CompraLigada_Deve_TirarARecorrenteEOEventoTratadoDeNovoNaoRefazer(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        List<IdDespesa> idsDespesasAntes = (await _api.ObterTodosAsync(db => db.Despesas)).ConvertAll(d => d.Id);
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrente, valor: compra.ValorVigente);
        await _api.ProcessarOutboxAsync();
        (await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista)).IdDespesaRecorrente.Should().Be(IdDespesaRecorrente.From(idRecorrente));

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, compra.Id.Value);
        await _api.TratarDeNovoAsync<DespesaRecorrenteCadastradaEvent>();

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _api.ObterTodosAsync(db => db.Despesas)).Select(d => d.Id).Should().BeEquivalentTo(idsDespesasAntes);
        DespesaAdiada gravada = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        gravada.IdDespesaRecorrente.Should().BeNull();
        gravada.LigacaoRecorrente.Should().Be(LigacaoRecorrente.Desfeita);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_PrevistaGravada_Deve_RetornarConflitoEManterARecorrente(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        MesReferencia mes)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        DespesaSimples despesa = await _api.GravarPrevistaSimplesAsync(idUsuario, beneficiarios, recorrente, mes);

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, despesa.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await _api.ObterTodosAsync(db => db.Despesas)).Single().IdDespesaRecorrente.Should().Be(despesa.IdDespesaRecorrente);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_DespesaNaoExiste_Deve_RetornarNaoEncontrado(CadastrarUsuarioRequest cadastro, Guid idDespesa)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, idDespesa);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_PrevistaNaoGravada_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        MesReferencia mes)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        DespesaSimples prevista = await _api.PreverSimplesAsync(idUsuario, beneficiarios, recorrente, mes);

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, prevista.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_DespesaDeOutroUsuario_Deve_RetornarNaoEncontradoSemDesfazer(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idOutroUsuario = await _api.CadastrarEImportarFaturaAsync(outroCadastro, fatura);
        DespesaAdiada compraOutroUsuario = await _api.ObterAdiadaDaCompraAsync(idOutroUsuario, fatura.CompraAVista);
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(
            idOutroUsuario,
            compraOutroUsuario,
            recorrente,
            valor: compraOutroUsuario.ValorVigente);
        await _api.ProcessarOutboxAsync();
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, compraOutroUsuario.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        DespesaAdiada gravada = await _api.ObterAdiadaDaCompraAsync(idOutroUsuario, fatura.CompraAVista);
        gravada.IdDespesaRecorrente.Should().Be(IdDespesaRecorrente.From(idRecorrente));
        gravada.LigacaoRecorrente.Should().Be(LigacaoRecorrente.Vigente);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("idDespesa");
    }

    private Task<HttpResponseMessage> DesfazerAsync(Guid idUsuario, Guid idDespesa)
    {
        return _api.CriarCliente(idUsuario).DeleteAsync(new Uri($"/api/despesas/{idDespesa}/recorrente", UriKind.Relative));
    }
}
