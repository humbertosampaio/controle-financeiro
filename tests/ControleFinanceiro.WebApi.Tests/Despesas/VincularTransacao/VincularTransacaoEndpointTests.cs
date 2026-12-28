using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.GerarDoMes;
using ControleFinanceiro.WebApi.Endpoints.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Empresas;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using ControleFinanceiro.WebApi.Tests.Transferencias;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;

[Collection(ApiCollection.Nome)]
public sealed class VincularTransacaoEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public VincularTransacaoEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Post_Quando_SimplesESaidaDoExtrato_Deve_PagarComOValorDaTransacao(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        GerarDespesasDoMesRequest geracao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaSimples despesa = await _api.GerarSimplesAsync(idUsuario, beneficiarios, recorrente, geracao);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa.Id.Value, new VincularTransacaoRequest { IdTransacao = transacao.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        VincularTransacaoResponse? corpo = await resposta.Content.ReadFromJsonAsync<VincularTransacaoResponse>();
        corpo.Should().Be(new VincularTransacaoResponse(
            despesa.Id.Value,
            IdParcela: null,
            NumeroParcela: null,
            despesa.Pagamento.ValorProjetado,
            transacao.ValorAbsoluto,
            transacao.Data,
            ValorCobrado: null,
            IdTransacaoEstorno: null));
        Pagamento gravado = (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaSimples>())).Single().Pagamento;
        gravado.Status.Should().Be(StatusPagamento.Pago);
        gravado.IdTransacao.Should().Be(transacao.Id);
        gravado.DataEfetiva.Should().Be(transacao.Data);
        gravado.ValorEfetivo.Should().Be(transacao.ValorAbsoluto);
        gravado.ValorProjetado.Should().Be(despesa.Pagamento.ValorProjetado);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_AdiadaECompraAVistaNoCartao_Deve_CobrarSemPagar(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente,
        GerarDespesasDoMesRequest geracao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        DespesaAdiada despesa = await _api.ImportarFaturaComPrevisaoAsync(idUsuario, fatura, fatura.CompraAVista, recorrente, geracao);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraAVista);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa.Id.Value, new VincularTransacaoRequest { IdTransacao = transacao.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        VincularTransacaoResponse? corpo = await resposta.Content.ReadFromJsonAsync<VincularTransacaoResponse>();
        corpo.Should().Be(new VincularTransacaoResponse(
            despesa.Id.Value,
            IdParcela: null,
            NumeroParcela: null,
            despesa.Pagamento.ValorProjetado,
            ValorEfetivo: null,
            DataEfetiva: null,
            transacao.ValorAbsoluto,
            IdTransacaoEstorno: null));
        DespesaAdiada gravada = (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>()))
            .Single(d => d.Id == despesa.Id);
        gravada.Cobranca.Should().Be(new Cobranca(transacao.Id, transacao.ValorAbsoluto));
        gravada.Pagamento.Should().Be(despesa.Pagamento);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_AdiadaECompraDeOutroFinalDaMesmaFatura_Deve_Cobrar(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente,
        GerarDespesasDoMesRequest geracao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        DespesaAdiada despesa = await _api.ImportarFaturaComPrevisaoAsync(idUsuario, fatura, fatura.CompraRepetida, recorrente, geracao);
        IReadOnlyList<DespesaAdiada> adiadas = await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>());
        TransacaoCartao doOutroFinal = (await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>()))
            .Single(t => t.Descricao == fatura.CompraRepetida.Descricao && adiadas.All(d => d.Cobranca?.IdTransacao != t.Id));

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa.Id.Value, new VincularTransacaoRequest { IdTransacao = doOutroFinal.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        doOutroFinal.IdCartao.Should().NotBe(despesa.IdCartao);
        DespesaAdiada gravada = (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>()))
            .Single(d => d.Id == despesa.Id);
        gravada.Cobranca.Should().Be(new Cobranca(doOutroFinal.Id, doOutroFinal.ValorAbsoluto));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_CompraJaEstornada_Deve_CobrarEEstornarADespesa(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente,
        GerarDespesasDoMesRequest geracao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        DespesaAdiada despesa = await _api.ImportarFaturaComPrevisaoAsync(
            idUsuario,
            fatura.ComEstornoIntegral(fatura.CompraAVista),
            fatura.CompraAVista,
            recorrente,
            geracao);
        Transacao compra = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraAVista);
        Transacao estorno = await _api.ObterTransacaoAsync(idUsuario, FaturaDeTeste.MontarEstornoIntegral(fatura.CompraAVista));

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa.Id.Value, new VincularTransacaoRequest { IdTransacao = compra.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        VincularTransacaoResponse? corpo = await resposta.Content.ReadFromJsonAsync<VincularTransacaoResponse>();
        corpo!.IdTransacaoEstorno.Should().Be(estorno.Id.Value);
        DespesaAdiada gravada = (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>()))
            .Single(d => d.Id == despesa.Id);
        gravada.Pagamento.Status.Should().Be(StatusPagamento.Estornado);
        gravada.Cobranca!.IdTransacao.Should().Be(compra.Id);
        gravada.Cobranca.IdTransacaoEstorno.Should().Be(estorno.Id);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_AdiadaJaCobradaPorOutraCompra_Deve_RetornarConflito(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente,
        GerarDespesasDoMesRequest geracao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ImportarFaturaComPrevisaoAsync(idUsuario, fatura, fatura.CompraAVista, recorrente, geracao);
        DespesaAdiada cobrada = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.OutraCompraAVista);
        Transacao livre = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraAVista);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, cobrada.Id.Value, new VincularTransacaoRequest { IdTransacao = livre.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>()))
            .Single(d => d.Id == cobrada.Id)
            .Cobranca.Should().Be(cobrada.Cobranca);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ParcelaDaCompra_Deve_CobrarSoAParcelaDoMesmoNumeroSemPagar(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa.Id.Value, new VincularTransacaoRequest { IdTransacao = transacao.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        ParcelaDespesa daFatura = despesa.Parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Numero);
        VincularTransacaoResponse? corpo = await resposta.Content.ReadFromJsonAsync<VincularTransacaoResponse>();
        corpo.Should().Be(new VincularTransacaoResponse(
            despesa.Id.Value,
            daFatura.Id.Value,
            fatura.Parcela.Numero,
            daFatura.ValorProjetado,
            ValorEfetivo: null,
            DataEfetiva: null,
            transacao.ValorAbsoluto,
            IdTransacaoEstorno: null));
        DespesaParcelada gravada = (await _api.ObterParceladasAsync()).Single();
        gravada.Parcelas.Should().HaveCount(fatura.Parcela.Total);
        gravada.Parcelas.Single(p => p.TemCobranca).Cobranca.Should().Be(new Cobranca(transacao.Id, transacao.ValorAbsoluto));
        Pagamento[] pendentes = despesa.Parcelas
            .Order()
            .Select(p => p.Pagamento)
            .ToArray();
        gravada.Parcelas
            .Order()
            .Select(p => p.Pagamento)
            .Should().Equal(pendentes);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_VinculoFoiDesfeito_Deve_RefazerEApagarORegistro(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        await _api.VincularComSucessoAsync(idUsuario, despesa.Id.Value, transacao.Id.Value);
        await _api.DesfazerVinculoComSucessoAsync(idUsuario, despesa.Id.Value, transacao.Id.Value);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa.Id.Value, new VincularTransacaoRequest { IdTransacao = transacao.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        DespesaParcelada gravada = (await _api.ObterParceladasAsync()).Single();
        gravada.TransacoesCobranca.Should().Equal(transacao.Id);
        gravada.VinculosDesfeitos.Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ParcelaDaFaturaSeguinte_Deve_CobrarAParcelaSeguinteNaMesmaDespesa(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura.NaFaturaSeguinte());
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        TransacaoCartao seguinte = (await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>())).Single(t => t.Parcela == fatura.ParcelaSeguinte);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa.Id.Value, new VincularTransacaoRequest { IdTransacao = seguinte.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await _api.ObterParceladasAsync()).Single().Parcelas
            .Single(p => p.TemCobranca)
            .NumeroParcela.Should().Be(fatura.ParcelaSeguinte.Numero);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_DespesaNaoExiste_Deve_RetornarNaoEncontrado(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura, Guid idInexistente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, idInexistente, new VincularTransacaoRequest { IdTransacao = transacao.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_TransacaoNaoExiste_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        VincularTransacaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa.Id.Value, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_TransacaoDeOutroUsuario_Deve_RetornarNaoEncontradoSemVincular(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura)
    {
        Guid idOutro = await _api.CadastrarUsuarioAsync(outroCadastro);
        await _api.ResolverEImportarExtratoAsync(idOutro, extrato);
        Transacao transacaoDoOutro = await _api.ObterTransacaoAsync(idOutro, extrato.Saida);
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa.Id.Value, new VincularTransacaoRequest { IdTransacao = transacaoDoOutro.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.ObterParceladasAsync())
            .Single()
            .Parcelas.Should().OnlyContain(p => p.Pagamento.IdTransacao == null);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_DespesaDeOutroUsuario_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura)
    {
        await _api.CadastrarEImportarFaturaAsync(outroCadastro, fatura);
        DespesaParcelada despesaDoOutro = (await _api.ObterParceladasAsync()).Single();
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesaDoOutro.Id.Value, new VincularTransacaoRequest { IdTransacao = transacao.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_TransacaoJaVinculada_Deve_RetornarConflitoNaTransacao(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        await _api.VincularComSucessoAsync(idUsuario, despesa.Id.Value, transacao.Id.Value);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa.Id.Value, new VincularTransacaoRequest { IdTransacao = transacao.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SaidaEmTransferenciaPropria_Deve_RetornarConflitoNaTransacaoSemPagar(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        GerarDespesasDoMesRequest geracao)
    {
        TransferenciaPropria transferencia = await _api.CadastrarETransferirAsync(cadastro, origem, destino);
        Guid idUsuario = transferencia.IdUsuario.Value;
        DespesaSimples despesa = await _api.GerarSimplesAsync(idUsuario, beneficiarios, recorrente, geracao);

        using HttpResponseMessage resposta = await _api.VincularAsync(
            idUsuario,
            despesa.Id.Value,
            new VincularTransacaoRequest { IdTransacao = transferencia.IdSaida.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaSimples>()))
            .Single()
            .Pagamento.Should().Be(despesa.Pagamento);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SaidaEhAporte_Deve_RetornarConflitoNaTransacaoSemPagar(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresa,
        ExtratoDeTeste extrato,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        GerarDespesasDoMesRequest geracao)
    {
        LancamentoConta linha = empresa.MontarLinhaComCnpj(extrato.Saida, extrato.Saida.Data);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.CadastrarEmpresaAsync(idUsuario, empresa);
        await _api.ResponderConexaoAsync(extrato.ComSaida(linha));
        await _api.SincronizarComSucessoAsync(idUsuario);
        Transacao aporte = await _api.ObterTransacaoAsync(idUsuario, linha);
        DespesaSimples despesa = await _api.GerarSimplesAsync(idUsuario, beneficiarios, recorrente, geracao);

        using HttpResponseMessage resposta = await _api.VincularAsync(
            idUsuario,
            despesa.Id.Value,
            new VincularTransacaoRequest { IdTransacao = aporte.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaSimples>()))
            .Single()
            .Pagamento.Should().Be(despesa.Pagamento);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_TransacaoJaPagaDespesaInteira_Deve_RetornarConflitoEManterAOutraDespesa(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        GerarDespesasDoMesRequest geracao)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaSimples inteira = await _api.GerarSimplesAsync(idUsuario, beneficiarios, recorrente, geracao);
        DespesaParcelada outra = (await _api.ObterParceladasAsync()).Single();
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await _api.VincularComSucessoAsync(idUsuario, inteira.Id.Value, transacao.Id.Value);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, outra.Id.Value, new VincularTransacaoRequest { IdTransacao = transacao.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaSimples>()))
            .Single()
            .Pagamento.IdTransacao.Should().Be(transacao.Id);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_DespesaJaPaga_Deve_RetornarConflitoNaTransacao(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        GerarDespesasDoMesRequest geracao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaSimples despesa = await _api.GerarSimplesAsync(idUsuario, beneficiarios, recorrente, geracao);
        Transacao primeira = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        Transacao segunda = await _api.ObterTransacaoAsync(idUsuario, extrato.OutraSaida);
        await _api.VincularComSucessoAsync(idUsuario, despesa.Id.Value, primeira.Id.Value);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa.Id.Value, new VincularTransacaoRequest { IdTransacao = segunda.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaSimples>()))
            .Single()
            .Pagamento.IdTransacao.Should().Be(primeira.Id);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_TransacaoEhEntrada_Deve_RetornarErroNaTransacaoSemVincular(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        GerarDespesasDoMesRequest geracao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaSimples despesa = await _api.GerarSimplesAsync(idUsuario, beneficiarios, recorrente, geracao);
        Transacao entrada = await _api.ObterTransacaoAsync(idUsuario, extrato.Entrada);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa.Id.Value, new VincularTransacaoRequest { IdTransacao = entrada.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaSimples>()))
            .Single()
            .Pagamento.EstaPago.Should().BeFalse();
    }

    [Fact]
    public async Task Post_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo()
    {
        using HttpResponseMessage resposta = await _api.VincularAsync(Guid.Empty, Guid.Empty, new VincularTransacaoRequest { IdTransacao = Guid.Empty });

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idUsuario", "idDespesa", "idTransacao");
    }
}
