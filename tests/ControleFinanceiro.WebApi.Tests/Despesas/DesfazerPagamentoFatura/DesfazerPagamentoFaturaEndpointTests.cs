using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.WebApi.Endpoints.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.ConciliarEstornos;
using ControleFinanceiro.WebApi.Tests.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes;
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
    public async Task Delete_Quando_FaturaPaga_Deve_VoltarAsAdiadasAPendenteComACobranca(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        DespesaAdiada fisico = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        List<DespesaAdiada> antes = await LerAdiadasAsync();
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, fisico.IdCartao, fisico.MesReferencia));

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, saida.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        List<DespesaAdiada> gravadas = await LerAdiadasAsync();
        gravadas.Should().BeEquivalentTo(antes);
        gravadas.Single(d => d.Id == fisico.Id).Cobranca.Should().NotBeNull();
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_ParcelaPaga_Deve_VoltarAParcelaAPendenteComACobranca(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        Transacao compra = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        await _api.VincularComSucessoAsync(idUsuario, despesa.Id.Value, compra.Id.Value);
        DespesaParcelada cobrada = (await _api.ObterParceladasAsync()).Single();
        ParcelaDespesa parcelaFatura = cobrada.Parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Numero);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, despesa.IdCartao, parcelaFatura.MesReferencia));

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, saida.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        IReadOnlyList<ParcelaDespesa> gravadas = (await _api.ObterParceladasAsync()).Single().Parcelas;
        gravadas.Should().BeEquivalentTo(cobrada.Parcelas);
        gravadas.Single(p => p.NumeroParcela == fatura.Parcela.Numero).Cobranca!.IdTransacao.Should().Be(compra.Id);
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
        DespesaAdiada despesaEstornada = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);

        using HttpResponseMessage resposta = await DesfazerAsync(idUsuario, saida.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        List<DespesaAdiada> gravadas = await LerAdiadasAsync();
        gravadas.Single(d => d.Id == despesa.Id).Should().BeEquivalentTo(despesaEstornada);
        gravadas.Where(d => d.Id != despesa.Id).Should().OnlyContain(d => d.Pagamento.Status == StatusPagamento.Pendente);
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
        (await LerAdiadasAsync())
            .Single(d => d.Id == fisico.Id)
            .Pagamento.IdTransacao.Should().Be(saidaDoOutro.Id);
    }

    [Fact]
    public async Task Delete_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo()
    {
        using HttpResponseMessage resposta = await DesfazerAsync(Guid.Empty, Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idUsuario", "idTransacao");
    }

    private Task<List<DespesaAdiada>> LerAdiadasAsync() => _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>());

    private Task<HttpResponseMessage> DesfazerAsync(Guid idUsuario, Guid idTransacao)
    {
        return _api.Client.DeleteAsync(new Uri($"/api/usuarios/{idUsuario}/despesas/pagamentos-fatura/{idTransacao}", UriKind.Relative));
    }
}
