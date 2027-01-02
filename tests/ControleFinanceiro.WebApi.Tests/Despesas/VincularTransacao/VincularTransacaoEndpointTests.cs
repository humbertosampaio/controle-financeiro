using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Despesas;
using ControleFinanceiro.Tests.Shared.Api.Despesas.PagarFatura;
using ControleFinanceiro.Tests.Shared.Api.Despesas.VincularTransacao;
using ControleFinanceiro.Tests.Shared.Api.Empresas;
using ControleFinanceiro.Tests.Shared.Api.Eventos;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.Tests.Shared.Api.Transferencias;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Endpoints.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using Microsoft.EntityFrameworkCore;
using Npgsql;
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
        MesReferencia mes)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaSimples despesa = await _api.GravarPrevistaSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa, transacao.Id);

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
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        DespesaAdiada despesa = await _api.ImportarFaturaComPrevisaoAsync(idUsuario, fatura, fatura.CompraAVista, recorrente);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraAVista);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa, transacao.Id);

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
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        DespesaAdiada despesa = await _api.ImportarFaturaComPrevisaoAsync(idUsuario, fatura, fatura.CompraRepetida, recorrente);
        IReadOnlyList<DespesaAdiada> adiadas = await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>());
        TransacaoCartao doOutroFinal = (await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoCartao>()))
            .Single(t => t.Descricao == fatura.CompraRepetida.Descricao && adiadas.All(d => d.Cobranca?.IdTransacao != t.Id));

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa, doOutroFinal.Id);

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
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        DespesaAdiada despesa = await _api.ImportarFaturaComPrevisaoAsync(
            idUsuario,
            fatura.ComEstornoIntegral(fatura.CompraAVista),
            fatura.CompraAVista,
            recorrente);
        Transacao compra = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraAVista);
        Transacao estorno = await _api.ObterTransacaoAsync(idUsuario, FaturaDeTeste.MontarEstornoIntegral(fatura.CompraAVista));

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa, compra.Id);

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
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ImportarFaturaComPrevisaoAsync(idUsuario, fatura, fatura.CompraAVista, recorrente);
        DespesaAdiada cobrada = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.OutraCompraAVista);
        Transacao livre = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraAVista);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, cobrada, livre.Id);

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

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa, transacao.Id);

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
            .Select(p => p.Pagamento)
            .ToArray();
        gravada.Parcelas
            .Select(p => p.Pagamento)
            .Should().Equal(pendentes);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_AdiadaEmFaturaPaga_Deve_ResponderComADespesaPaga(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaAdiada despesa = await _api.ImportarFaturaComPrevisaoAsync(idUsuario, fatura, fatura.CompraAVista, recorrente);
        Transacao compra = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraAVista);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, despesa.IdCartao, despesa.MesReferencia));

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa, compra.Id);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        VincularTransacaoResponse? corpo = await resposta.Content.ReadFromJsonAsync<VincularTransacaoResponse>();
        corpo!.ValorEfetivo.Should().Be(compra.ValorAbsoluto);
        corpo.DataEfetiva.Should().Be(saida.Data);
        DespesaAdiada gravada = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        gravada.Id.Should().Be(despesa.Id);
        gravada.Cobranca.Should().Be(new Cobranca(compra.Id, compra.ValorAbsoluto));
        gravada.Pagamento.Should().Be(despesa.Pagamento);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ParcelaEmFaturaPaga_Deve_ResponderComAParcelaPaga(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        Transacao compra = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        MesReferencia mesParcela = despesa.Parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Numero).MesReferencia;
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, despesa.IdCartao, mesParcela));

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa, compra.Id);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        VincularTransacaoResponse? corpo = await resposta.Content.ReadFromJsonAsync<VincularTransacaoResponse>();
        corpo!.ValorEfetivo.Should().Be(compra.ValorAbsoluto);
        corpo.DataEfetiva.Should().Be(saida.Data);
        ParcelaDespesa parcelaGravada = (await _api.ObterParceladasAsync()).Single().Parcelas.Single(p => p.TemCobranca);
        parcelaGravada.NumeroParcela.Should().Be(fatura.Parcela.Numero);
        parcelaGravada.Cobranca.Should().Be(new Cobranca(compra.Id, compra.ValorAbsoluto));
        parcelaGravada.Pagamento.EstaPendente.Should().BeTrue();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_VinculoFoiDesfeito_Deve_RefazerEApagarORegistro(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        await _api.VincularComSucessoAsync(idUsuario, despesa, transacao.Id);
        await _api.DesfazerVinculoComSucessoAsync(idUsuario, despesa.Id.Value, transacao.Id.Value);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa, transacao.Id);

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

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa, seguinte.Id);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await _api.ObterParceladasAsync()).Single().Parcelas
            .Single(p => p.TemCobranca)
            .NumeroParcela.Should().Be(fatura.ParcelaSeguinte.Numero);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_DespesaNaoExiste_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idInexistente,
        VincularTransacaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, idInexistente, requisicao with { IdTransacao = transacao.Id.Value });

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_TransacaoNaoExiste_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        IdTransacao idInexistente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa, idInexistente);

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

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa, transacaoDoOutro.Id);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.ObterParceladasAsync())
            .Single()
            .Parcelas.Should().OnlyContain(p => p.Cobranca == null);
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

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesaDoOutro, transacao.Id);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_TransacaoJaVinculada_Deve_RetornarConflitoNaTransacao(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        await _api.VincularComSucessoAsync(idUsuario, despesa, transacao.Id);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa, transacao.Id);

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
        MesReferencia mes)
    {
        TransferenciaPropria transferencia = await _api.CadastrarETransferirAsync(cadastro, origem, destino);
        Guid idUsuario = transferencia.IdUsuario.Value;
        DespesaSimples despesa = await _api.GravarPrevistaSimplesAsync(idUsuario, beneficiarios, recorrente, mes);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa, transferencia.IdSaida);

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaSimples>()))
            .Single()
            .Pagamento.Should().Be(despesa.Pagamento);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SaidaPagouFatura_Deve_RetornarConflitoNaTransacaoSemPagar(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        MesReferencia mes,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaSimples despesa = await _api.GravarPrevistaSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        IdCartao idCartao = (await _api.ObterParceladasAsync()).Single().IdCartao;
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, idCartao, fatura.Vencimento.Mes));

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa, saida.Id);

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
        MesReferencia mes)
    {
        LancamentoConta linha = empresa.MontarLinhaComCnpj(extrato.Saida, extrato.Saida.Data);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.CadastrarEmpresaAsync(idUsuario, empresa);
        await _api.ResponderConexaoAsync(extrato.ComSaida(linha));
        await _api.SincronizarComSucessoAsync(idUsuario);
        Transacao aporte = await _api.ObterTransacaoAsync(idUsuario, linha);
        DespesaSimples despesa = await _api.GravarPrevistaSimplesAsync(idUsuario, beneficiarios, recorrente, mes);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa, aporte.Id);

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
        MesReferencia mes)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaSimples inteira = await _api.PreverSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
        DespesaParcelada outra = (await _api.ObterParceladasAsync()).Single();
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await _api.VincularComSucessoAsync(idUsuario, inteira, transacao.Id);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, outra, transacao.Id);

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
        MesReferencia mes)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaSimples despesa = await _api.PreverSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
        Transacao primeira = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        Transacao segunda = await _api.ObterTransacaoAsync(idUsuario, extrato.OutraSaida);
        await _api.VincularComSucessoAsync(idUsuario, despesa, primeira.Id);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa, segunda.Id);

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
        MesReferencia mes)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaSimples despesa = await _api.GravarPrevistaSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
        Transacao entrada = await _api.ObterTransacaoAsync(idUsuario, extrato.Entrada);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, despesa, entrada.Id);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaSimples>()))
            .Single()
            .Pagamento.EstaPago.Should().BeFalse();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_DespesaDeOutroMes_Deve_RetornarNaoEncontradoSemPagar(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        MesReferencia mes)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaSimples despesa = await _api.GravarPrevistaSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);

        using HttpResponseMessage resposta = await _api.VincularAsync(
            idUsuario,
            despesa.Id.Value,
            despesa.MesReferencia.Posterior(),
            transacao.Id);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaSimples>()))
            .Single()
            .Pagamento.Should().Be(despesa.Pagamento);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_PrevistaNaoGravada_Deve_GravarPagaComOIdDaListagem(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        MesReferencia mes)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaSimples prevista = await _api.PreverSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
        Guid idPrevista = await _api.ObterIdDespesaListadaAsync(idUsuario, prevista.IdDespesaRecorrente!.Value.Value, mes);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, idPrevista, mes, transacao.Id);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        VincularTransacaoResponse? corpo = await resposta.Content.ReadFromJsonAsync<VincularTransacaoResponse>();
        corpo!.IdDespesa.Should().Be(idPrevista);
        DespesaSimples gravada = (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaSimples>())).Single();
        gravada.Id.Value.Should().Be(idPrevista);
        gravada.MesReferencia.Should().Be(mes);
        gravada.Pagamento.IdTransacao.Should().Be(transacao.Id);
        (await _api.ObterIdDespesaListadaAsync(idUsuario, gravada.IdDespesaRecorrente!.Value.Value, mes)).Should().Be(idPrevista);
    }

    // A importação cria uma avulsa para a compra, e desfazer o vínculo dela deixa a compra livre para a prevista.
    [Theory, ApiAutoData]
    public async Task Post_Quando_PrevistaNaoGravadaECompraJaEstornada_Deve_GravarEstornada(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura.ComEstornoIntegral(fatura.CompraAVista));
        DespesaAdiada avulsa = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Transacao compra = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraAVista);
        Transacao estorno = await _api.ObterTransacaoAsync(idUsuario, FaturaDeTeste.MontarEstornoIntegral(fatura.CompraAVista));
        await _api.DesfazerVinculoComSucessoAsync(idUsuario, avulsa.Id.Value, compra.Id.Value);
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, avulsa, recorrente, avulsa.ValorVigente);
        Guid idPrevista = await _api.ObterIdDespesaListadaAsync(idUsuario, idRecorrente, avulsa.MesReferencia);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, idPrevista, avulsa.MesReferencia, compra.Id);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        DespesaAdiada gravada = (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>()))
            .Single(d => d.Id == IdDespesa.From(idPrevista));
        gravada.Pagamento.Status.Should().Be(StatusPagamento.Estornado);
        gravada.Cobranca!.IdTransacao.Should().Be(compra.Id);
        gravada.Cobranca.IdTransacaoEstorno.Should().Be(estorno.Id);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_CompraLigadaOcupouOLugarDaPrevista_Deve_RetornarNaoEncontradoSemGravar(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Transacao livre = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrente, compra.ValorVigente);
        Guid idPrevista = await _api.ObterIdDespesaListadaAsync(idUsuario, idRecorrente, compra.MesReferencia);
        await _api.ProcessarOutboxAsync();
        (await _api.ObterIdDespesaListadaAsync(idUsuario, idRecorrente, compra.MesReferencia)).Should().Be(compra.Id.Value);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, idPrevista, compra.MesReferencia, livre.Id);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.ObterTodosAsync(db => db.Despesas)).Should().NotContain(d => d.Id == IdDespesa.From(idPrevista));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_VinculoDaPrevistaRecusado_Deve_NaoGravarNada(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        MesReferencia mes)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaSimples prevista = await _api.PreverSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
        Transacao entrada = await _api.ObterTransacaoAsync(idUsuario, extrato.Entrada);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, prevista, entrada.Id);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await _api.ObterTodosAsync(db => db.Despesas)).Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_PrevistaVenceNaFaturaSeguinte_Deve_RetornarErroNaTransacaoSemGravar(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada avulsa = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Transacao compra = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraAVista);
        await _api.DesfazerVinculoComSucessoAsync(idUsuario, avulsa.Id.Value, compra.Id.Value);
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, avulsa, recorrente, avulsa.ValorVigente);
        MesReferencia mesSeguinte = avulsa.MesReferencia.Posterior();
        Guid idPrevista = await _api.ObterIdDespesaListadaAsync(idUsuario, idRecorrente, mesSeguinte);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, idPrevista, mesSeguinte, compra.Id);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
        (await _api.ObterTodosAsync(db => db.Despesas)).Should().NotContain(d => d.Id == IdDespesa.From(idPrevista));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_DuasRequisicoesSimultaneasNaPrevista_Deve_GravarUmaLinhaSo(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        MesReferencia mes)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaSimples prevista = await _api.PreverSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        Transacao outraSaida = await _api.ObterTransacaoAsync(idUsuario, extrato.OutraSaida);
        Task<HttpResponseMessage> requisicaoVinculo;
        Task<HttpResponseMessage> outraRequisicaoVinculo;
        await using (NpgsqlConnection bloqueio = await BloquearInclusaoDespesasAsync())
        {
            requisicaoVinculo = _api.VincularAsync(idUsuario, prevista, saida.Id);
            outraRequisicaoVinculo = _api.VincularAsync(idUsuario, prevista, outraSaida.Id);
            await EsperarComandosBloqueadosAsync(bloqueio, quantidade: 2);
        }

        // O servidor de teste propaga a exceção que a API publicada responde como 500.
        Func<Task> esperarOsDois = () => Task.WhenAll(requisicaoVinculo, outraRequisicaoVinculo);
        (await esperarOsDois.Should().ThrowExactlyAsync<DbUpdateException>())
            .WithInnerExceptionExactly<PostgresException>()
            .Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
        (Task<HttpResponseMessage> requisicaoAceita, IdTransacao idTransacaoVinculada) = requisicaoVinculo.IsCompletedSuccessfully
            ? (requisicaoVinculo, saida.Id)
            : (outraRequisicaoVinculo, outraSaida.Id);
        using HttpResponseMessage resposta = await requisicaoAceita;
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        DespesaSimples gravada = (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaSimples>())).Single();
        gravada.Id.Should().Be(prevista.Id);
        gravada.Pagamento.IdTransacao.Should().Be(idTransacaoVinculada);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.VincularAsync(idUsuario, Guid.Empty, new VincularTransacaoRequest());

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idDespesa", "idTransacao", "mesDespesa.ano", "mesDespesa.mes");
    }

    /// <summary>
    /// Segura a tabela de despesas numa transação de outra conexão: as requisições leem, mas a gravação delas espera. Fechar a
    /// conexão desfaz a transação e solta o bloqueio.
    /// </summary>
    private async Task<NpgsqlConnection> BloquearInclusaoDespesasAsync()
    {
        NpgsqlConnection conexao = new(_api.ConexaoDoContainer);
        await conexao.OpenAsync();
        NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await using NpgsqlCommand comando = new("LOCK TABLE despesas IN SHARE MODE", conexao, transacao);
        await comando.ExecuteNonQueryAsync();

        return conexao;
    }

    /// <summary>Espera, com um prazo, que essa quantidade de comandos esteja parada no bloqueio da tabela de despesas.</summary>
    private static async Task EsperarComandosBloqueadosAsync(NpgsqlConnection conexao, int quantidade)
    {
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(30));
        await using NpgsqlCommand comando = new("SELECT count(*) FROM pg_locks WHERE relation = 'despesas'::regclass AND NOT granted", conexao);
        while ((long)(await comando.ExecuteScalarAsync(prazo.Token))! < quantidade)
            await Task.Delay(TimeSpan.FromMilliseconds(50), prazo.Token);
    }
}
