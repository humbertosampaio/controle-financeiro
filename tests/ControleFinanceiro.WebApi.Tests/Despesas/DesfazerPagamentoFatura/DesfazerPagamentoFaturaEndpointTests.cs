using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Despesas.ConciliarEstornos;
using ControleFinanceiro.Tests.Shared.Api.Despesas.ListarDoMes;
using ControleFinanceiro.Tests.Shared.Api.Despesas.PagarFatura;
using ControleFinanceiro.Tests.Shared.Api.Despesas.VincularTransacao;
using ControleFinanceiro.Tests.Shared.Api.Eventos;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Despesas.ListarDoMes;
using ControleFinanceiro.WebApi.Endpoints.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Despesas.DesfazerPagamentoFatura;

[Collection(ApiCollection.Nome)]
public sealed class DesfazerPagamentoFaturaEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public DesfazerPagamentoFaturaEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Delete_Quando_FaturaPaga_Deve_ApagarOPagamentoEListarAsDespesasPendentes(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        DespesaAdiada fisico = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        List<Despesa> despesasAntes = await _api.ObterTodosAsync(db => db.Despesas);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, fisico.IdCartao, fisico.MesReferencia));

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, saida.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _api.ObterTodosAsync(db => db.PagamentosFaturas)).Should().BeEmpty();
        await _api.DeveManterDespesasAsync(despesasAntes);
        (await _api.ListarDespesasMesAsync(idUsuario, fisico.MesReferencia))
            .Single(d => d.Id == fisico.Id.Value)
            .Should().Match<ListarDespesasDoMesResponse.Despesa>(d =>
                d.StatusPagamento == StatusPagamento.Pendente && d.IdTransacao == null && d.IdTransacaoCobranca != null);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_ParcelaPaga_Deve_ListarAParcelaPendenteComACobranca(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        Transacao compra = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        await _api.VincularComSucessoAsync(idUsuario, despesa, compra.Id);
        ParcelaDespesa parcelaFatura = despesa.Parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Numero);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, despesa.IdCartao, parcelaFatura.MesReferencia));

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, saida.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _api.ObterTodosAsync(db => db.PagamentosFaturas)).Should().BeEmpty();
        (await _api.ListarDespesasMesAsync(idUsuario, parcelaFatura.MesReferencia))
            .Single(d => d.Id == despesa.Id.Value)
            .Should().Match<ListarDespesasDoMesResponse.Despesa>(d =>
                d.StatusPagamento == StatusPagamento.Pendente && d.IdTransacao == null && d.IdTransacaoCobranca == compra.Id.Value);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_DespesaPagaFoiEstornada_Deve_ManterOEstorno(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura.ComEstornoIntegral(fatura.CompraAVista));
        DespesaAdiada despesa = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, despesa.IdCartao, despesa.MesReferencia));
        await _api.ConciliarEstornosComSucessoAsync(idUsuario);

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, saida.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _api.ObterTodosAsync(db => db.PagamentosFaturas)).Should().BeEmpty();
        (await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista)).Pagamento.Status.Should().Be(StatusPagamento.Estornado);
        IReadOnlyList<ListarDespesasDoMesResponse.Despesa> listadas = await _api.ListarDespesasMesAsync(idUsuario, despesa.MesReferencia);
        listadas.Single(d => d.Id == despesa.Id.Value).StatusPagamento.Should().Be(StatusPagamento.Estornado);
        listadas.Where(d => d.Id != despesa.Id.Value)
            .Should().NotBeEmpty()
            .And.OnlyContain(d => d.StatusPagamento == StatusPagamento.Pendente);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_SaidaNaoPagouFatura_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, saida.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_TransacaoNaoExiste_Deve_RetornarNaoEncontrado(CadastrarUsuarioRequest cadastro, Guid idTransacao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, idTransacao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_SaidaDeOutroUsuario_Deve_RetornarNaoEncontradoSemDesfazer(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idOutro = await _api.CadastrarEImportarExtratoEFaturaAsync(outroCadastro, extrato, fatura);
        DespesaAdiada fisico = await _api.ObterAdiadaDaCompraAsync(idOutro, fatura.CompraAVista);
        Transacao saidaDoOutro = await _api.ObterTransacaoAsync(idOutro, extrato.Saida);
        await _api.PagarFaturaComSucessoAsync(idOutro, requisicao.Pagando(saidaDoOutro, fisico.IdCartao, fisico.MesReferencia));
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, saidaDoOutro.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.ObterTodosAsync(db => db.PagamentosFaturas))
            .Should().ContainSingle()
            .Which.IdSaida.Should().Be(saidaDoOutro.Id);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
    }

    private Task<HttpResponseMessage> DesfazerAsync(Guid idUsuario, Guid idTransacao)
    {
        return _api.CriarCliente(idUsuario).DeleteAsync(new Uri($"/api/despesas/pagamentos-fatura/{idTransacao}", UriKind.Relative));
    }
}
