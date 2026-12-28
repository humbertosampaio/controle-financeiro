using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.GerarDoMes;
using ControleFinanceiro.WebApi.Endpoints.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Empresas;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using ControleFinanceiro.WebApi.Tests.Transferencias;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Despesas.PagarFatura;

[Collection(ApiCollection.Nome)]
public sealed class PagarFaturaEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public PagarFaturaEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Post_Quando_DoisFinaisDaMesmaFatura_Deve_PagarAsCobrancasDosDoisComADataDaSaida(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        DespesaAdiada fisico = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        IReadOnlyList<Transacao> compras = (await _api.ObterTodosAsync(db => db.Transacoes))
            .Where(t => fatura.ComprasAVista.Any(c => c.Descricao == t.Descricao))
            .ToList();
        IReadOnlyList<DespesaAdiada> cobradas = (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>()))
            .Where(d => d.Cobranca != null && compras.Any(c => c.Id == d.Cobranca.IdTransacao))
            .ToList();
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);

        using HttpResponseMessage resposta = await _api.PagarFaturaAsync(idUsuario, requisicao.Pagando(saida, fisico.IdCartao, fisico.MesReferencia));

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        PagarFaturaResponse? corpo = await resposta.Content.ReadFromJsonAsync<PagarFaturaResponse>();
        cobradas.Should().HaveSameCount(fatura.ComprasAVista).And.Contain(d => d.IdCartao != fisico.IdCartao);
        corpo!.Pagas.Should().BeEquivalentTo(cobradas.Select(d => new PagarFaturaResponse.DespesaPaga(
            d.Id.Value,
            d.Cobranca!.Valor,
            saida.Data,
            Parcela: null)));
        IReadOnlyList<DespesaAdiada> gravadas = (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>()))
            .Where(d => d.MesReferencia == fisico.MesReferencia)
            .ToList();
        gravadas.Select(d => d.Pagamento).Should().OnlyContain(p => p.Status == StatusPagamento.Pago && p.IdTransacao == saida.Id && p.DataEfetiva == saida.Data);
        gravadas.Single(d => d.Id == fisico.Id).Pagamento.ValorEfetivo.Should().Be(fatura.CompraAVista.ValorAbsoluto);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ParcelaCobrada_Deve_PagarAParcelaDoMes(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        Transacao compra = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        await _api.VincularComSucessoAsync(idUsuario, despesa.Id.Value, compra.Id.Value);
        ParcelaDespesa parcelaFatura = despesa.Parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Numero);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);

        using HttpResponseMessage resposta = await _api.PagarFaturaAsync(idUsuario, requisicao.Pagando(saida, despesa.IdCartao, parcelaFatura.MesReferencia));

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        PagarFaturaResponse? corpo = await resposta.Content.ReadFromJsonAsync<PagarFaturaResponse>();
        // A parcela da fatura vence com as compras à vista dela, cujas adiadas a mesma saída também paga.
        corpo!.Pagas.Should().ContainSingle(p => p.IdDespesa == despesa.Id.Value).Which.Should().Be(new PagarFaturaResponse.DespesaPaga(
            despesa.Id.Value,
            compra.ValorAbsoluto,
            saida.Data,
            new PagarFaturaResponse.ParcelaPaga(parcelaFatura.Id.Value, fatura.Parcela.Numero, fatura.Parcela.Total)));
        Pagamento gravado = (await _api.ObterParceladasAsync()).Single().Parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Numero).Pagamento;
        gravado.IdTransacao.Should().Be(saida.Id);
        gravado.ValorEfetivo.Should().Be(compra.ValorAbsoluto);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SemCobrancaPendente_Deve_RetornarEntidadeNaoProcessavel(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        GerarDespesasDoMesRequest geracao,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        MesReferencia semCompras = fatura.MesVencimento.Posterior();
        (DespesaAdiada fisico, _) = await _api.GerarAdiadaEmCadaFinalAsync(
            idUsuario,
            fatura,
            beneficiarios,
            recorrente,
            geracao with { Ano = semCompras.Ano, Mes = semCompras.Mes });
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);

        using HttpResponseMessage resposta = await _api.PagarFaturaAsync(idUsuario, requisicao.Pagando(saida, fisico.IdCartao, fisico.MesReferencia));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("idCartao");
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>())).Should().OnlyContain(d => !d.Pagamento.EstaPago);
    }

    [Theory]
    [InlineApiAutoData(false)]
    [InlineApiAutoData(true)]
    public async Task Post_Quando_TransacaoNaoEhSaidaDaConta_Deve_RetornarEntidadeNaoProcessavel(
        bool compraCartao,
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        DespesaAdiada fisico = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, compraCartao ? fatura.CompraAVista : extrato.Entrada);

        using HttpResponseMessage resposta = await _api.PagarFaturaAsync(idUsuario, requisicao.Pagando(transacao, fisico.IdCartao, fisico.MesReferencia));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>())).Should().OnlyContain(d => !d.Pagamento.EstaPago);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SaidaJaPagaUmaSimples_Deve_RetornarConflito(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        CadastrarLoteBeneficiariosRequest beneficiariosDaSimples,
        CadastrarDespesaRecorrenteRequest recorrenteDaSimples,
        GerarDespesasDoMesRequest geracao,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        DespesaAdiada fisico = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        DespesaSimples simples = await _api.GerarSimplesAsync(idUsuario, beneficiariosDaSimples, recorrenteDaSimples, geracao);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await _api.VincularComSucessoAsync(idUsuario, simples.Id.Value, saida.Id.Value);

        using HttpResponseMessage resposta = await _api.PagarFaturaAsync(idUsuario, requisicao.Pagando(saida, fisico.IdCartao, fisico.MesReferencia));

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>())).Should().OnlyContain(d => !d.Pagamento.EstaPago);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SaidaEmTransferenciaPropria_Deve_RetornarConflitoNaTransacaoSemPagar(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        TransferenciaPropria transferencia = await _api.CadastrarETransferirAsync(cadastro, origem, destino);
        Guid idUsuario = transferencia.IdUsuario.Value;
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);
        DespesaAdiada fisico = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        TransacaoConta saida = await _api.ObterTransacaoContaAsync(transferencia.IdSaida);

        using HttpResponseMessage resposta = await _api.PagarFaturaAsync(idUsuario, requisicao.Pagando(saida, fisico.IdCartao, fisico.MesReferencia));

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>())).Should().OnlyContain(d => !d.Pagamento.EstaPago);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SaidaEhAporte_Deve_RetornarConflitoNaTransacaoSemPagar(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresa,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        LancamentoConta linha = empresa.MontarLinhaComCnpj(extrato.Saida, extrato.Saida.Data);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.CadastrarEmpresaAsync(idUsuario, empresa);
        await _api.ResponderConexaoAsync(extrato.ComSaida(linha));
        await _api.SincronizarComSucessoAsync(idUsuario);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);
        DespesaAdiada fisico = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Transacao aporte = await _api.ObterTransacaoAsync(idUsuario, linha);

        using HttpResponseMessage resposta = await _api.PagarFaturaAsync(idUsuario, requisicao.Pagando(aporte, fisico.IdCartao, fisico.MesReferencia));

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>())).Should().OnlyContain(d => !d.Pagamento.EstaPago);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SaidaJaPagouOutroMes_Deve_RetornarConflito(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        DespesaAdiada fisico = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, fisico.IdCartao, fisico.MesReferencia));

        using HttpResponseMessage resposta = await _api.PagarFaturaAsync(idUsuario, requisicao.Pagando(saida, fisico.IdCartao, fisico.MesReferencia.Posterior()));

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_OutraSaidaJaPagouAFatura_Deve_RetornarConflito(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        DespesaAdiada fisico = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        Transacao outraSaida = await _api.ObterTransacaoAsync(idUsuario, extrato.OutraSaida);
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, fisico.IdCartao, fisico.MesReferencia));

        using HttpResponseMessage resposta = await _api.PagarFaturaAsync(idUsuario, requisicao.Pagando(outraSaida, fisico.IdCartao, fisico.MesReferencia));

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("idCartao");
        (await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista)).Pagamento.IdTransacao.Should().Be(saida.Id);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_TransacaoNaoExiste_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        DespesaAdiada fisico = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);

        using HttpResponseMessage resposta = await _api.PagarFaturaAsync(idUsuario, requisicao with { IdCartao = fisico.IdCartao.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_CartaoNaoExiste_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);

        using HttpResponseMessage resposta = await _api.PagarFaturaAsync(idUsuario, requisicao with { IdTransacao = saida.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Post_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo()
    {
        PagarFaturaRequest invalida = new() { Ano = 0, Mes = 13 };

        using HttpResponseMessage resposta = await _api.PagarFaturaAsync(Guid.Empty, invalida);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idUsuario", "idTransacao", "idCartao", "ano", "mes");
    }
}
