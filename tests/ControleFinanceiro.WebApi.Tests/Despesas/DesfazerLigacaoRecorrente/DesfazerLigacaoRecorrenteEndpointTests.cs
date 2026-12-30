using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.GerarDoMes;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.GerarDoMes;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes;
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
    public async Task Delete_Quando_CompraLigada_Deve_TirarARecorrenteEAGeracaoSeguinteNaoRefazer(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        List<IdDespesa> idsDespesasAntes = (await _api.ObterTodosAsync(db => db.Despesas)).ConvertAll(d => d.Id);
        await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrente, valor: compra.ValorVigente);
        GerarDespesasDoMesResponse primeiraGeracao = await _api.GerarDoMesComSucessoAsync(idUsuario, fatura.MesVencimento);
        primeiraGeracao.Ligadas.Should().Be(1);

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, compra.Id.Value);
        GerarDespesasDoMesResponse geracaoSeguinte = await _api.GerarDoMesComSucessoAsync(idUsuario, fatura.MesVencimento);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        geracaoSeguinte.Should().Be(new GerarDespesasDoMesResponse(Geradas: 0, Ligadas: 0, AConfirmar: 0, SemCompra: 1, JaExistentes: 0));
        (await _api.ObterTodosAsync(db => db.Despesas)).Select(d => d.Id).Should().BeEquivalentTo(idsDespesasAntes);
        DespesaAdiada gravada = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        gravada.IdDespesaRecorrente.Should().BeNull();
        gravada.LigacaoRecorrente.Should().Be(LigacaoRecorrente.Desfeita);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_GeradaPelaRecorrente_Deve_RetornarConflitoEManterARecorrente(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        GerarDespesasDoMesRequest geracao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        DespesaSimples despesa = await _api.GerarSimplesAsync(idUsuario, beneficiarios, recorrente, geracao);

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
        Guid idPrevista = await _api.PreverSimplesAsync(idUsuario, beneficiarios, recorrente, mes);

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, idPrevista);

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
        await _api.GerarDoMesComSucessoAsync(idOutroUsuario, fatura.MesVencimento);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, compraOutroUsuario.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        DespesaAdiada gravada = await _api.ObterAdiadaDaCompraAsync(idOutroUsuario, fatura.CompraAVista);
        gravada.IdDespesaRecorrente.Should().Be(IdDespesaRecorrente.From(idRecorrente));
        gravada.LigacaoRecorrente.Should().Be(LigacaoRecorrente.Vigente);
    }

    [Fact]
    public async Task Delete_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo()
    {
        using HttpResponseMessage resposta = await DesfazerAsync(Guid.Empty, Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idUsuario", "idDespesa");
    }

    private Task<HttpResponseMessage> DesfazerAsync(Guid idUsuario, Guid idDespesa)
    {
        return _api.Client.DeleteAsync(new Uri($"/api/usuarios/{idUsuario}/despesas/{idDespesa}/recorrente", UriKind.Relative));
    }
}
