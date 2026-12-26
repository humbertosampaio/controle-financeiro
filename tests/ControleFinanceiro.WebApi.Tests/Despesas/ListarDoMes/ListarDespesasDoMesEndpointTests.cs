using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.GerarDoMes;
using ControleFinanceiro.WebApi.Endpoints.Despesas.ListarDoMes;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarCartao;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.ConciliarEstornos;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes;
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
        await GerarAsync(idUsuario, mesReferencia);
        await GerarAsync(idUsuario, outroMes);
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(outroCadastro);
        await _api.CadastrarDespesaRecorrenteAsync(
            idOutroUsuario,
            await ComItensDoUsuarioAsync(idOutroUsuario, beneficiarios, noPix));
        await GerarAsync(idOutroUsuario, mesReferencia);

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, mesReferencia.Mes, mesReferencia.Ano);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        ListarDespesasDoMesResponse? corpo = await resposta.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        DateOnly ocorrenciaNoCredito = mesReferencia.Anterior().NoDia(noCredito.DiaOcorrencia).Value;
        DateOnly ocorrenciaNoPix = mesReferencia.NoDia(noPix.DiaOcorrencia).Value;
        corpo!.Despesas.Should().BeEquivalentTo(
            [
                Esperada(noCredito, ocorrenciaNoCredito, idNoCredito, mesReferencia.NoDia(comCiclo.DiaVencimento).Value),
                Esperada(noPix, ocorrenciaNoPix, idNoPix, ocorrenciaNoPix),
            ],
            opcoes => opcoes.Excluding(d => d.Id).WithStrictOrdering());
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
        [Frozen] MesReferencia mesReferencia,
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
        await _api.VincularComSucessoAsync(idUsuario, despesa.Id.Value, transacao.Id.Value);

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, mesReferencia.Mes, mesReferencia.Ano);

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
        DespesaSimples despesa = await _api.GerarSimplesBeneficiarioIdentificadoAsync(idUsuario, transacao, recorrente);
        VinculoAutomatico registro = await _api.VincularAutomaticamenteAsync(transacao, despesa, modelo);

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, despesa.MesReferencia.Mes, despesa.MesReferencia.Ano);

        ListarDespesasDoMesResponse? corpo = await resposta.Content.ReadFromJsonAsync<ListarDespesasDoMesResponse>();
        ListarDespesasDoMesResponse.Despesa lida = corpo!.Despesas.Should().ContainSingle().Subject;
        lida.IdTransacao.Should().Be(transacao.Id.Value);
        lida.VinculoAutomatico!.Confianca.Should().Be(registro.Confianca);
        lida.VinculoAutomatico.Criterios.Should().Equal(registro.Criterios.Select(c => c.Value).Order());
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
        await _api.VincularComSucessoAsync(idUsuario, parcelada.Id.Value, transacao.Id.Value);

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
        await _api.VincularComSucessoAsync(idUsuario, parcelada.Id.Value, compra.Id.Value);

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

    [Fact]
    public async Task Get_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo()
    {
        using HttpResponseMessage resposta = await ListarAsync(Guid.Empty, mes: 13, ano: 0);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idUsuario", "ano", "mes");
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

    /// <summary>A despesa pendente que a recorrente gera, com o id da despesa vazio: o teste não o confere.</summary>
    private static ListarDespesasDoMesResponse.Despesa Esperada(
        CadastrarDespesaRecorrenteRequest recorrente,
        DateOnly dataOcorrencia,
        Guid idDespesaRecorrente,
        DateOnly dataPagamentoProjetada)
    {
        return new(
            Id: Guid.Empty,
            recorrente.IdBeneficiario,
            recorrente.Descricao!,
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

    private async Task GerarAsync(Guid idUsuario, MesReferencia mesReferencia)
    {
        using HttpResponseMessage resposta = await _api.Client.PostAsJsonAsync(
            new Uri($"/api/usuarios/{idUsuario}/despesas/geracoes", UriKind.Relative),
            new GerarDespesasDoMesRequest { Ano = mesReferencia.Ano, Mes = mesReferencia.Mes });
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private Task<HttpResponseMessage> ListarAsync(Guid idUsuario, int mes, int ano) =>
        _api.Client.GetAsync(new Uri($"/api/usuarios/{idUsuario}/despesas?ano={ano}&mes={mes}", UriKind.Relative));
}
