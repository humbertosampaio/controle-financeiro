using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Beneficiarios;
using ControleFinanceiro.Tests.Shared.Api.Cartoes.AlterarCicloFatura;
using ControleFinanceiro.Tests.Shared.Api.Despesas;
using ControleFinanceiro.Tests.Shared.Api.Despesas.ConciliarEstornos;
using ControleFinanceiro.Tests.Shared.Api.Despesas.ListarDoMes;
using ControleFinanceiro.Tests.Shared.Api.Despesas.PagarFatura;
using ControleFinanceiro.Tests.Shared.Api.Despesas.VincularTransacao;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Cartoes.Adicionar;
using ControleFinanceiro.WebApi.Endpoints.Cartoes.AlterarCicloFatura;
using ControleFinanceiro.WebApi.Endpoints.Categorias.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas;
using ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.ListarDoMes;
using ControleFinanceiro.WebApi.Endpoints.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Despesas.ListarDoMes;

[Collection(ApiCollection.Nome)]
public sealed class ListarDespesasDoMesEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ListarDespesasDoMesEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Get_Quando_DespesasEmVariosMeses_Deve_ListarSoAsDoMesDoUsuarioPorDataDeOcorrencia(
        MesReferencia mesReferencia,
        MesReferencia outroMes,
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        AdicionarCartaoRequest cartao,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        CadastrarDespesaRecorrenteRequest doUsuario = await ComItensDoUsuarioAsync(idUsuario, beneficiarios, recorrente);
        // Com esse ciclo, a ocorrência no dia 5 fica no mês anterior ao do pagamento, antes da despesa no Pix.
        AdicionarCartaoRequest comCiclo = cartao with { DiaFechamento = 25, DiaVencimento = 10 };
        Guid idCartao = await _api.AdicionarCartaoAsync(idUsuario, comCiclo);
        CadastrarDespesaRecorrenteRequest noPix = doUsuario with
        {
            Descricao = "Aluguel",
            FormaPagamento = FormaPagamento.Pix,
            IdCartao = null,
            DiaOcorrencia = 20,
        };
        CadastrarDespesaRecorrenteRequest noCredito = doUsuario with
        {
            Descricao = "Streaming",
            FormaPagamento = FormaPagamento.Credito,
            IdCartao = idCartao,
            DiaOcorrencia = 5,
        };
        Guid idNoPix = await _api.CadastrarDespesaRecorrenteAsync(idUsuario, noPix);
        Guid idNoCredito = await _api.CadastrarDespesaRecorrenteAsync(idUsuario, noCredito);
        await GravarPrevistasAsync(idNoPix, idNoCredito, mesReferencia);
        await GravarPrevistasAsync(idNoPix, idNoCredito, outroMes);
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(outroCadastro);
        Guid idRecorrenteOutroUsuario = await _api.CadastrarDespesaRecorrenteAsync(
            idOutroUsuario,
            await ComItensDoUsuarioAsync(idOutroUsuario, beneficiarios, noPix));
        await _api.GravarPrevistaAsync(await _api.PreverSimplesAsync(idRecorrenteOutroUsuario, mesReferencia));

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, mesReferencia.Mes, mesReferencia.Ano);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        ListarDespesasDoMesResponse? corpo = await resposta.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        DateOnly ocorrenciaNoCredito = mesReferencia.Anterior().NoDia(noCredito.DiaOcorrencia).Value;
        DateOnly ocorrenciaNoPix = mesReferencia.NoDia(noPix.DiaOcorrencia).Value;
        corpo!.Despesas.Should().BeEquivalentTo(
            [
                Esperada(noCredito, SituacaoDespesaMes.Registrada, ocorrenciaNoCredito, idNoCredito, mesReferencia.NoDia(comCiclo.DiaVencimento).Value),
                Esperada(noPix, SituacaoDespesaMes.Registrada, ocorrenciaNoPix, idNoPix, ocorrenciaNoPix),
            ],
            opcoes => opcoes.Excluding(d => d.Id).WithStrictOrdering());
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_SemDespesaGravada_Deve_TrazerAPrevistaSemGravar(
        MesReferencia mesReferencia,
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        CadastrarDespesaRecorrenteRequest noPix = await MontarRecorrenteNoPixAsync(idUsuario, beneficiarios, recorrente);
        Guid idRecorrente = await _api.CadastrarDespesaRecorrenteAsync(idUsuario, noPix);

        ListarDespesasDoMesResponse.Despesa prevista = await ObterUnicaAsync(idUsuario, mesReferencia);

        DateOnly ocorrencia = mesReferencia.NoDia(noPix.DiaOcorrencia).Value;
        prevista.Should().BeEquivalentTo(
            Esperada(noPix, SituacaoDespesaMes.Prevista, ocorrencia, idRecorrente, ocorrencia),
            opcoes => opcoes.Excluding(d => d.Id));
        prevista.Id.Should().NotBeEmpty();
        (await _api.ObterTodosAsync(db => db.Despesas)).Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_MesAnteriorAoInicio_Deve_NaoTrazerAPrevista(
        MesReferencia mesInicio,
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        CadastrarDespesaRecorrenteRequest noPix = await MontarRecorrenteNoPixAsync(idUsuario, beneficiarios, recorrente);
        await _api.CadastrarDespesaRecorrenteAsync(
            idUsuario,
            noPix with { Inicio = new InicioRecorrenteDto { Ano = mesInicio.Ano, Mes = mesInicio.Mes } });
        MesReferencia mesAnterior = mesInicio.Anterior();

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, mesAnterior.Mes, mesAnterior.Ano);

        ListarDespesasDoMesResponse? corpo = await resposta.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        corpo!.Despesas.Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_ValorDaRecorrenteMuda_Deve_MudarAPrevistaEManterAGravada(
        MesReferencia mesGravado,
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        AlterarDespesaRecorrenteRequest alteracao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        CadastrarDespesaRecorrenteRequest recorrenteNoPix = await MontarRecorrenteNoPixAsync(idUsuario, beneficiarios, recorrente);
        Guid idRecorrente = await _api.CadastrarDespesaRecorrenteAsync(idUsuario, recorrenteNoPix);
        await _api.GravarPrevistaAsync(await _api.PreverSimplesAsync(idRecorrente, mesGravado));

        using HttpResponseMessage resposta = await _api.AlterarRecorrenteAsync(
            idUsuario,
            idRecorrente,
            alteracao with { MargemValor = null, Inicio = null });

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ObterUnicaAsync(idUsuario, mesGravado.Anterior())).ValorProjetado.Should().Be(alteracao.Valor);
        (await ObterUnicaAsync(idUsuario, mesGravado)).ValorProjetado.Should().Be(recorrenteNoPix.Valor);
        (await ObterUnicaAsync(idUsuario, mesGravado.Posterior())).ValorProjetado.Should().Be(alteracao.Valor);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_CicloDoCartaoMuda_Deve_MudarAPrevistaEManterOId(
        MesReferencia mesReferencia,
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        AdicionarCartaoRequest cartao,
        CadastrarDespesaRecorrenteRequest recorrente,
        AlterarCicloFaturaCartaoRequest novoCiclo)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idCartao = await _api.AdicionarCartaoAsync(idUsuario, cartao);
        IReadOnlyList<Guid> idsBeneficiarios = await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios);
        await _api.CadastrarRecorrenteNoCreditoAsync(
            idUsuario,
            IdBeneficiario.From(idsBeneficiarios[0]),
            IdCartao.From(idCartao),
            recorrente,
            recorrente.Valor);
        ListarDespesasDoMesResponse.Despesa antes = await ObterUnicaAsync(idUsuario, mesReferencia);

        await _api.AlterarCicloFaturaCartaoComSucessoAsync(idUsuario, idCartao, novoCiclo);

        ListarDespesasDoMesResponse.Despesa depois = await ObterUnicaAsync(idUsuario, mesReferencia);
        depois.Id.Should().Be(antes.Id);
        antes.DataPagamentoProjetada.Should().Be(mesReferencia.NoDia(cartao.DiaVencimento).Value);
        depois.DataPagamentoProjetada.Should().Be(mesReferencia.NoDia(novoCiclo.DiaVencimento).Value);
    }

    // Sem o worker, a compra da recorrente ainda não foi ligada a ela.
    [Theory, ApiAutoData]
    public async Task Get_Quando_FaturaImportadaComCompraCandidata_Deve_TrazerAPrevistaAConferir(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrente, compra.ValorVigente);

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, compra.MesReferencia.Mes, compra.MesReferencia.Ano);

        ListarDespesasDoMesResponse? corpo = await resposta.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        ListarDespesasDoMesResponse.Despesa lida = corpo!.Despesas.Should().ContainSingle(d => d.IdDespesaRecorrente == idRecorrente).Subject;
        lida.Situacao.Should().Be(SituacaoDespesaMes.AConferir);
        lida.PossuiCompraCandidata.Should().BeTrue();
    }

    // A primeira parcela é anterior à da fatura, e a importação a dá por paga.
    [Theory, ApiAutoData]
    public async Task Get_Quando_MesPrimeiraParcela_Deve_TrazerAParcelaPaga(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaParcelada parcelada = (await _api.ObterParceladasAsync()).Single();
        ParcelaDespesa primeira = parcelada.Parcelas.Single(p => p.NumeroParcela == 1);

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, primeira.MesReferencia.Mes, primeira.MesReferencia.Ano);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        ListarDespesasDoMesResponse.Despesa despesa = await LerParcelaDoMesAsync(resposta, parcelada, primeira, fatura);
        despesa.StatusPagamento.Should().Be(StatusPagamento.Pago);
        despesa.DataPagamentoEfetiva.Should().Be(primeira.Pagamento.DataEfetiva);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_MesUltimaParcela_Deve_TrazerAParcelaPendente(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaParcelada parcelada = (await _api.ObterParceladasAsync()).Single();
        ParcelaDespesa ultima = parcelada.Parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Total);

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, ultima.MesReferencia.Mes, ultima.MesReferencia.Ano);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        ListarDespesasDoMesResponse.Despesa despesa = await LerParcelaDoMesAsync(resposta, parcelada, ultima, fatura);
        despesa.StatusPagamento.Should().Be(StatusPagamento.Pendente);
        despesa.DataPagamentoEfetiva.Should().BeNull();
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_MesForaDasParcelas_Deve_NaoTrazerADespesa(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        MesReferencia depoisUltima = (await _api.ObterParceladasAsync()).Single().Parcelas.Max(p => p.MesReferencia)!.Posterior();

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, depoisUltima.Mes, depoisUltima.Ano);

        ListarDespesasDoMesResponse? corpo = await resposta.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        corpo!.Despesas.Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_SimplesVinculada_Deve_TrazerOValorEfetivoEATransacao(
        MesReferencia mes,
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaSimples prevista = await _api.PreverSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await _api.VincularComSucessoAsync(idUsuario, prevista, transacao.Id);

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, mes.Mes, mes.Ano);

        ListarDespesasDoMesResponse? corpo = await resposta.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        ListarDespesasDoMesResponse.Despesa lida = corpo!.Despesas.Should().ContainSingle().Subject;
        lida.ValorEfetivo.Should().Be(transacao.ValorAbsoluto);
        lida.IdTransacao.Should().Be(transacao.Id.Value);
        lida.VinculoAutomatico.Should().BeNull();
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_VinculadaPeloAgente_Deve_TrazerOVinculoAutomatico(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        CadastrarDespesaRecorrenteRequest recorrente,
        VinculoAutomatico modelo)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        DespesaSimples despesa = await _api.GravarPrevistaBeneficiarioIdentificadoAsync(idUsuario, transacao, recorrente);
        VinculoAutomatico registro = await _api.VincularAutomaticamenteAsync(transacao, despesa, modelo);

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, despesa.MesReferencia.Mes, despesa.MesReferencia.Ano);

        ListarDespesasDoMesResponse? corpo = await resposta.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        ListarDespesasDoMesResponse.Despesa lida = corpo!.Despesas.Should().ContainSingle().Subject;
        lida.IdTransacao.Should().Be(transacao.Id.Value);
        lida.VinculoAutomatico!.Confianca.Should().Be(registro.Confianca);
        lida.VinculoAutomatico.Criterios.Should().Equal(registro.Criterios.Itens.Select(c => c.Value));
        lida.VinculoAutomatico.RegistradoEm.Should().Be(registro.RegistradoEm);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_ParcelaVinculadaPeloAgente_Deve_TrazerOVinculoAutomaticoSoNoMesDela(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        VinculoAutomatico modelo)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaParcelada parcelada = (await _api.ObterParceladasAsync()).Single();
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        VinculoAutomatico registro = await _api.VincularAutomaticamenteAsync(transacao, parcelada, modelo);
        MesReferencia mesParcela = transacao.MesDespesa;
        MesReferencia mesSeguinte = mesParcela.Posterior();

        using HttpResponseMessage noMes = await ListarAsync(idUsuario, mesParcela.Mes, mesParcela.Ano);
        using HttpResponseMessage noMesSeguinte = await ListarAsync(idUsuario, mesSeguinte.Mes, mesSeguinte.Ano);

        ListarDespesasDoMesResponse? corpo = await noMes.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        // A parcela da fatura vence com as compras à vista dela, que também viram despesas do mês.
        ListarDespesasDoMesResponse.Despesa lida = corpo!.Despesas.Should().ContainSingle(d => d.Id == parcelada.Id.Value).Subject;
        lida.VinculoAutomatico!.RegistradoEm.Should().Be(registro.RegistradoEm);
        ListarDespesasDoMesResponse? corpoSeguinte = await noMesSeguinte.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        corpoSeguinte!.Despesas.Should().ContainSingle().Which.VinculoAutomatico.Should().BeNull();
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_ParcelaCobrada_Deve_TrazerACobrancaDaParcelaDoMesComoPendente(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaParcelada parcelada = (await _api.ObterParceladasAsync()).Single();
        MesReferencia mesParcelaFatura = parcelada.Parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Numero).MesReferencia;
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        await _api.VincularComSucessoAsync(idUsuario, parcelada, transacao.Id);

        using HttpResponseMessage noMes = await ListarAsync(idUsuario, mesParcelaFatura.Mes, mesParcelaFatura.Ano);
        using HttpResponseMessage noMesSeguinte = await ListarAsync(idUsuario, mesParcelaFatura.Posterior().Mes, mesParcelaFatura.Posterior().Ano);

        ListarDespesasDoMesResponse? corpo = await noMes.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        // A parcela da fatura vence com as compras à vista dela, que também viram despesas do mês.
        ListarDespesasDoMesResponse.Despesa lida = corpo!.Despesas.Should().ContainSingle(d => d.Id == parcelada.Id.Value).Subject;
        lida.StatusPagamento.Should().Be(StatusPagamento.Pendente);
        lida.IdTransacaoCobranca.Should().Be(transacao.Id.Value);
        lida.ValorCobrado.Should().Be(transacao.ValorAbsoluto);
        lida.IdTransacao.Should().BeNull();
        ListarDespesasDoMesResponse? corpoSeguinte = await noMesSeguinte.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        ListarDespesasDoMesResponse.Despesa seguinte = corpoSeguinte!.Despesas.Should().ContainSingle().Subject;
        seguinte.IdTransacaoCobranca.Should().BeNull();
        seguinte.ValorCobrado.Should().BeNull();
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_AdiadaCobrada_Deve_TrazerACobrancaComoPendente(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);
        DespesaAdiada despesa = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraAVista);

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, despesa.MesReferencia.Mes, despesa.MesReferencia.Ano);

        ListarDespesasDoMesResponse? corpo = await resposta.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        ListarDespesasDoMesResponse.Despesa lida = corpo!.Despesas.Should().ContainSingle(d => d.Id == despesa.Id.Value).Subject;
        lida.StatusPagamento.Should().Be(StatusPagamento.Pendente);
        lida.IdTransacaoCobranca.Should().Be(transacao.Id.Value);
        lida.ValorCobrado.Should().Be(transacao.ValorAbsoluto);
        lida.IdTransacao.Should().BeNull();
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_FaturaDaCobradaFoiPaga_Deve_TrazerPagaComASaida(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarEImportarExtratoEFaturaAsync(cadastro, extrato, fatura);
        DespesaAdiada adiada = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        DespesaAdiada adiadaVirtual = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVistaVirtual);
        DespesaParcelada parcelada = (await _api.ObterParceladasAsync()).Single();
        Transacao compraParcelada = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        await _api.VincularComSucessoAsync(idUsuario, parcelada, compraParcelada.Id);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, adiada.IdCartao, adiada.MesReferencia));

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, adiada.MesReferencia.Mes, adiada.MesReferencia.Ano);

        ListarDespesasDoMesResponse? corpo = await resposta.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        ListarDespesasDoMesResponse.Despesa adiadaLida = corpo!.Despesas.Should().ContainSingle(d => d.Id == adiada.Id.Value).Subject;
        ListarDespesasDoMesResponse.Despesa adiadaVirtualLida = corpo.Despesas.Should().ContainSingle(d => d.Id == adiadaVirtual.Id.Value).Subject;
        ListarDespesasDoMesResponse.Despesa parceladaLida = corpo.Despesas.Should().ContainSingle(d => d.Id == parcelada.Id.Value).Subject;
        adiadaLida.ValorEfetivo.Should().Be(fatura.CompraAVista.ValorAbsoluto);
        adiadaVirtual.IdCartao.Should().NotBe(adiada.IdCartao, "a saída paga a fatura dos dois cartões");
        adiadaVirtualLida.ValorEfetivo.Should().Be(fatura.CompraAVistaVirtual.ValorAbsoluto);
        parceladaLida.ValorEfetivo.Should().Be(fatura.CompraParcelada.ValorAbsoluto);
        new[] { adiadaLida, adiadaVirtualLida, parceladaLida }.Should().OnlyContain(d =>
            d.StatusPagamento == StatusPagamento.Pago && d.DataPagamentoEfetiva == saida.Data && d.IdTransacao == saida.Id.Value);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_AdiadaEstornada_Deve_TrazerOEstornoEACobranca(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura.ComEstornoIntegral(fatura.CompraAVista));
        await _api.ConciliarEstornosComSucessoAsync(idUsuario);
        DespesaAdiada despesa = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Transacao compra = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraAVista);
        Transacao estorno = await _api.ObterTransacaoAsync(idUsuario, FaturaDeTeste.MontarEstornoIntegral(fatura.CompraAVista));

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, despesa.MesReferencia.Mes, despesa.MesReferencia.Ano);

        ListarDespesasDoMesResponse? corpo = await resposta.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        ListarDespesasDoMesResponse.Despesa lida = corpo!.Despesas.Should().ContainSingle(d => d.Id == despesa.Id.Value).Subject;
        lida.StatusPagamento.Should().Be(StatusPagamento.Estornado);
        lida.IdTransacaoCobranca.Should().Be(compra.Id.Value);
        lida.IdTransacaoEstorno.Should().Be(estorno.Id.Value);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_ParcelaEstornada_Deve_TrazerOEstornoNoMesDelaEASeguinteCancelada(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura.ComEstornoIntegral(fatura.CompraParcelada));
        DespesaParcelada parcelada = (await _api.ObterParceladasAsync()).Single();
        MesReferencia mesParcelaFatura = parcelada.Parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Numero).MesReferencia;
        MesReferencia mesSeguinte = mesParcelaFatura.Posterior();
        Transacao compra = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        Transacao estorno = await _api.ObterTransacaoAsync(idUsuario, FaturaDeTeste.MontarEstornoIntegral(fatura.CompraParcelada));
        await _api.VincularComSucessoAsync(idUsuario, parcelada, compra.Id);

        using HttpResponseMessage respostaMesParcela = await ListarAsync(idUsuario, mesParcelaFatura.Mes, mesParcelaFatura.Ano);
        using HttpResponseMessage respostaMesSeguinte = await ListarAsync(idUsuario, mesSeguinte.Mes, mesSeguinte.Ano);

        ListarDespesasDoMesResponse? corpo = await respostaMesParcela.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        ListarDespesasDoMesResponse.Despesa despesaEstornada = corpo!.Despesas.Should().ContainSingle(d => d.Id == parcelada.Id.Value).Subject;
        despesaEstornada.StatusPagamento.Should().Be(StatusPagamento.Estornado);
        despesaEstornada.IdTransacaoEstorno.Should().Be(estorno.Id.Value);
        ListarDespesasDoMesResponse? corpoSeguinte = await respostaMesSeguinte.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        ListarDespesasDoMesResponse.Despesa despesaCancelada = corpoSeguinte!.Despesas.Should().ContainSingle().Subject;
        despesaCancelada.StatusPagamento.Should().Be(StatusPagamento.Cancelado);
        despesaCancelada.IdTransacaoEstorno.Should().BeNull();
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_CategoriaDoBeneficiarioMuda_Deve_MudarADaCompraJaImportada(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarLoteCategoriasRequest categorias)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada despesa = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        IReadOnlyList<Guid> idsCategorias = await _api.CadastrarCategoriasAsync(idUsuario, categorias);

        Guid? idCategoriaInicial = await ObterIdCategoriaListadaAsync(idUsuario, despesa, despesa.MesReferencia);
        await _api.AlterarCategoriaBeneficiarioAsync(idUsuario, despesa.IdBeneficiario.Value, idsCategorias[0]);
        Guid? idCategoriaDefinida = await ObterIdCategoriaListadaAsync(idUsuario, despesa, despesa.MesReferencia);
        await _api.AlterarCategoriaBeneficiarioAsync(idUsuario, despesa.IdBeneficiario.Value, idsCategorias[1]);
        Guid? idCategoriaTrocada = await ObterIdCategoriaListadaAsync(idUsuario, despesa, despesa.MesReferencia);

        idCategoriaInicial.Should().BeNull();
        idCategoriaDefinida.Should().Be(idsCategorias[0]);
        idCategoriaTrocada.Should().Be(idsCategorias[1]);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_ParceladaSemCategoria_Deve_TrazerADoBeneficiario(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaParcelada parcelada = (await _api.ObterParceladasAsync()).Single();
        Guid idCategoria = await _api.ObterIdCategoriaOutrosAsync(idUsuario);
        await _api.AlterarCategoriaBeneficiarioAsync(idUsuario, parcelada.IdBeneficiario.Value, idCategoria);

        Guid? idCategoriaPrimeiraParcela = await ObterIdCategoriaListadaAsync(idUsuario, parcelada, parcelada.Parcelas[0].MesReferencia);
        Guid? idCategoriaUltimaParcela = await ObterIdCategoriaListadaAsync(idUsuario, parcelada, parcelada.Parcelas[^1].MesReferencia);

        idCategoriaPrimeiraParcela.Should().Be(idCategoria);
        idCategoriaUltimaParcela.Should().Be(idCategoria);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_DespesaEBeneficiarioTemCategoria_Deve_TrazerADaDespesa(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarLoteCategoriasRequest categorias)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada despesa = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        IReadOnlyList<Guid> idsCategorias = await _api.CadastrarCategoriasAsync(idUsuario, categorias);
        await _api.AlterarCategoriaDespesaAsync(idUsuario, despesa.Id.Value, idsCategorias[0]);
        await _api.AlterarCategoriaBeneficiarioAsync(idUsuario, despesa.IdBeneficiario.Value, idsCategorias[1]);

        Guid? idCategoriaListada = await ObterIdCategoriaListadaAsync(idUsuario, despesa, despesa.MesReferencia);

        idCategoriaListada.Should().Be(idsCategorias[0]);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, mes: 13, ano: 0);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("ano", "mes");
    }

    /// <summary>A única despesa da resposta, conferida com a parcela do mês, no cartão e no dia de vencimento da fatura.</summary>
    private static async Task<ListarDespesasDoMesResponse.Despesa> LerParcelaDoMesAsync(
        HttpResponseMessage resposta,
        DespesaParcelada parcelada,
        ParcelaDespesa parcelaMes,
        FaturaDeTeste fatura)
    {
        ListarDespesasDoMesResponse? corpo = await resposta.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        ListarDespesasDoMesResponse.Despesa despesa = corpo!.Despesas.Should().ContainSingle().Subject;
        despesa.Id.Should().Be(parcelada.Id.Value);
        despesa.Parcela.Should().Be(new ListarDespesasDoMesResponse.ParcelaDoMes(parcelaMes.Id.Value, parcelaMes.NumeroParcela, fatura.Parcela.Total));
        despesa.IdCartao.Should().Be(parcelada.IdCartao.Value);
        despesa.FormaPagamento.Should().Be(FormaPagamento.Credito);
        despesa.ValorProjetado.Should().Be(fatura.CompraParcelada.ValorAbsoluto);
        despesa.DataPagamentoProjetada.Should().Be(parcelaMes.MesReferencia.Inicio.AddDays(fatura.Vencimento.Value.Day - 1));

        return despesa;
    }

    private async Task<Guid?> ObterIdCategoriaListadaAsync(Guid idUsuario, Despesa despesa, MesReferencia mes)
    {
        IReadOnlyList<ListarDespesasDoMesResponse.Despesa> despesas = await _api.ListarDespesasMesAsync(idUsuario, mes);

        return despesas.Should().ContainSingle(d => d.Id == despesa.Id.Value).Subject.IdCategoria;
    }

    /// <summary>A única despesa que a listagem do mês traz.</summary>
    private async Task<ListarDespesasDoMesResponse.Despesa> ObterUnicaAsync(Guid idUsuario, MesReferencia mesReferencia)
    {
        using HttpResponseMessage resposta = await ListarAsync(idUsuario, mesReferencia.Mes, mesReferencia.Ano);
        ListarDespesasDoMesResponse? corpo = await resposta.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();

        return corpo!.Despesas.Should().ContainSingle().Subject;
    }

    /// <summary>A recorrente no Pix, com os itens do usuário.</summary>
    private async Task<CadastrarDespesaRecorrenteRequest> MontarRecorrenteNoPixAsync(
        Guid idUsuario,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        CadastrarDespesaRecorrenteRequest doUsuario = await ComItensDoUsuarioAsync(idUsuario, beneficiarios, recorrente);

        return doUsuario with { FormaPagamento = FormaPagamento.Pix, IdCartao = null };
    }

    /// <summary>A recorrente com um beneficiário cadastrado e a categoria Outros do usuário.</summary>
    private async Task<CadastrarDespesaRecorrenteRequest> ComItensDoUsuarioAsync(
        Guid idUsuario,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        IReadOnlyList<Guid> idsBeneficiarios = await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios);
        Guid idOutros = (await _api.ObterTodosAsync(db => db.Categorias))
            .Single(c => c.IdUsuario == IdUsuario.From(idUsuario))
            .Id.Value;

        return recorrente with { IdBeneficiario = idsBeneficiarios[0], IdCategoria = idOutros };
    }

    /// <summary>A despesa pendente da recorrente, com o id da despesa vazio: o teste não o confere.</summary>
    private static ListarDespesasDoMesResponse.Despesa Esperada(
        CadastrarDespesaRecorrenteRequest recorrente,
        SituacaoDespesaMes situacao,
        DateOnly dataOcorrencia,
        Guid idDespesaRecorrente,
        DateOnly dataPagamentoProjetada)
    {
        return new(
            Id: Guid.Empty,
            situacao,
            PossuiCompraCandidata: false,
            recorrente.IdBeneficiario,
            recorrente.Descricao,
            recorrente.IdCategoria,
            dataOcorrencia,
            recorrente.FormaPagamento,
            recorrente.IdCartao,
            idDespesaRecorrente,
            recorrente.Valor,
            ValorEfetivo: null,
            StatusPagamento.Pendente,
            dataPagamentoProjetada,
            DataPagamentoEfetiva: null,
            IdTransacao: null,
            IdTransacaoCobranca: null,
            ValorCobrado: null,
            IdTransacaoEstorno: null,
            VinculoAutomatico: null,
            Parcela: null);
    }

    private async Task GravarPrevistasAsync(Guid idNoPix, Guid idNoCredito, MesReferencia mesReferencia)
    {
        await _api.GravarPrevistaAsync(await _api.PreverSimplesAsync(idNoPix, mesReferencia));
        await _api.GravarPrevistaAsync(await _api.PreverAdiadaAsync(idNoCredito, mesReferencia));
    }

    private Task<HttpResponseMessage> ListarAsync(Guid idUsuario, int mes, int ano) =>
        _api.CriarCliente(idUsuario).GetAsync(new Uri($"/api/despesas?ano={ano}&mes={mes}", UriKind.Relative));
}
