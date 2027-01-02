using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.PagamentosFatura;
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
using ControleFinanceiro.WebApi.Endpoints.Cartoes.Adicionar;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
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
    public async Task Post_Quando_DoisFinaisDaMesmaFatura_Deve_RegistrarOPagamentoDosDoisSemAlterarDespesa(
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
        List<Despesa> despesasAntes = await _api.ObterTodosAsync(db => db.Despesas);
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
        PagamentoFatura gravado = (await _api.ObterTodosAsync(db => db.PagamentosFaturas)).Should().ContainSingle().Subject;
        gravado.IdSaida.Should().Be(saida.Id);
        gravado.Data.Should().Be(saida.Data);
        gravado.Cartoes.Should().Contain(cobradas.Select(d => CartaoFaturaPaga.Criar(d.IdCartao, fisico.MesReferencia)));
        await _api.DeveManterDespesasAsync(despesasAntes);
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
        await _api.VincularComSucessoAsync(idUsuario, despesa, compra.Id);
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
        PagamentoFatura gravado = (await _api.ObterTodosAsync(db => db.PagamentosFaturas)).Should().ContainSingle().Subject;
        gravado.IdSaida.Should().Be(saida.Id);
        gravado.Cobre(despesa.IdCartao, parcelaFatura.MesReferencia).Should().BeTrue();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturaImportadaSemDespesa_Deve_RegistrarOPagamentoComAListaVazia(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        await _api.ImportarFaturaSemBeneficiariosAsync(idUsuario, fatura.Completa());
        Cartao fisico = await ObterCartaoFisicoAsync(fatura);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);

        using HttpResponseMessage resposta = await _api.PagarFaturaAsync(idUsuario, requisicao.Pagando(saida, fisico.Id, fatura.MesVencimento));

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        PagarFaturaResponse? corpo = await resposta.Content.ReadFromJsonAsync<PagarFaturaResponse>();
        corpo!.Pagas.Should().BeEmpty();
        (await _api.ObterTodosAsync(db => db.PagamentosFaturas))
            .Should().ContainSingle()
            .Which.IdSaida.Should().Be(saida.Id);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_RepetidoDepoisDeCartaoNovo_Deve_IncluirOCartaoEDevolverTodasAsPagas(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        AdicionarCartaoRequest cartaoNovo,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        Cartao fisico = await ObterCartaoFisicoAsync(fatura);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        PagarFaturaRequest pagamento = requisicao.Pagando(saida, fisico.Id, fatura.MesVencimento);
        using HttpResponseMessage respostaPrimeira = await _api.PagarFaturaAsync(idUsuario, pagamento);
        PagarFaturaResponse? corpoPrimeira = await respostaPrimeira.Content.ReadFromJsonAsync<PagarFaturaResponse>();
        Guid idCartaoNovo = await _api.AdicionarCartaoAsync(idUsuario, cartaoNovo with
        {
            Banco = fisico.Banco,
            DiaVencimento = fisico.CicloFatura.DiaVencimento,
            DiaFechamento = fisico.CicloFatura.DiaFechamento,
            Papel = PapelCartao.Adicional,
        });

        using HttpResponseMessage respostaRepetida = await _api.PagarFaturaAsync(idUsuario, pagamento);

        respostaRepetida.StatusCode.Should().Be(HttpStatusCode.OK);
        PagarFaturaResponse? corpoRepetida = await respostaRepetida.Content.ReadFromJsonAsync<PagarFaturaResponse>();
        corpoRepetida!.Pagas.Should().NotBeEmpty().And.BeEquivalentTo(corpoPrimeira!.Pagas);
        (await _api.ObterTodosAsync(db => db.PagamentosFaturas))
            .Should().ContainSingle()
            .Which.Cobre(IdCartao.From(idCartaoNovo), fatura.MesVencimento).Should().BeTrue();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturaNaoImportada_Deve_RetornarEntidadeNaoProcessavel(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        Cartao fisico = await ObterCartaoFisicoAsync(fatura);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);

        using HttpResponseMessage resposta = await _api.PagarFaturaAsync(idUsuario, requisicao.Pagando(saida, fisico.Id, fatura.MesVencimento.Posterior()));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("idCartao");
        (await _api.ObterTodosAsync(db => db.PagamentosFaturas)).Should().BeEmpty();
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
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        // Sem beneficiário, a compra não cobra despesa: a que cobra é recusada antes, por já estar vinculada.
        await _api.ImportarFaturaSemBeneficiariosAsync(idUsuario, fatura.Completa());
        Cartao fisico = await ObterCartaoFisicoAsync(fatura);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, compraCartao ? fatura.CompraAVista : extrato.Entrada);

        using HttpResponseMessage resposta = await _api.PagarFaturaAsync(idUsuario, requisicao.Pagando(transacao, fisico.Id, fatura.MesVencimento));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
        (await _api.ObterTodosAsync(db => db.PagamentosFaturas)).Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_SaidaJaPagaUmaSimples_Deve_RetornarConflito(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        CadastrarLoteBeneficiariosRequest beneficiariosDaSimples,
        CadastrarDespesaRecorrenteRequest recorrenteDaSimples,
        MesReferencia mes,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        DespesaAdiada fisico = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        DespesaSimples simples = await _api.PreverSimplesAsync(idUsuario, beneficiariosDaSimples, recorrenteDaSimples, mes);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await _api.VincularComSucessoAsync(idUsuario, simples, saida.Id);

        using HttpResponseMessage resposta = await _api.PagarFaturaAsync(idUsuario, requisicao.Pagando(saida, fisico.IdCartao, fisico.MesReferencia));

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await resposta.CamposComErroAsync()).Should().Equal("idTransacao");
        (await _api.ObterTodosAsync(db => db.PagamentosFaturas)).Should().BeEmpty();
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
        (await _api.ObterTodosAsync(db => db.PagamentosFaturas)).Should().BeEmpty();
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
        (await _api.ObterTodosAsync(db => db.PagamentosFaturas)).Should().BeEmpty();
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
        (await _api.ObterTodosAsync(db => db.PagamentosFaturas))
            .Should().ContainSingle()
            .Which.IdSaida.Should().Be(saida.Id);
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

    [Theory, ApiAutoData]
    public async Task Post_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        PagarFaturaRequest invalida = new() { Ano = 0, Mes = 13 };

        using HttpResponseMessage resposta = await _api.PagarFaturaAsync(idUsuario, invalida);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idTransacao", "idCartao", "ano", "mes");
    }

    private async Task<Cartao> ObterCartaoFisicoAsync(FaturaDeTeste fatura) =>
        (await _api.ObterTodosAsync(db => db.Cartoes)).Single(c => c.Sufixo == fatura.SufixoFisico);
}
