using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Despesas;
using ControleFinanceiro.Tests.Shared.Api.Despesas.PagarFatura;
using ControleFinanceiro.Tests.Shared.Api.Despesas.VincularTransacao;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Despesas.DesfazerVinculo;

[Collection(ApiCollection.Nome)]
public sealed class DesfazerVinculoEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public DesfazerVinculoEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Delete_Quando_SimplesVinculada_Deve_VoltarParaPendenteERegistrarOVinculoDesfeito(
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
        await _api.VincularComSucessoAsync(idUsuario, despesa, transacao.Id);

        using HttpResponseMessage resposta = await _api.DesfazerVinculoAsync(idUsuario, despesa.Id.Value, transacao.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        DespesaSimples gravada = (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaSimples>())).Single();
        gravada.Pagamento.Should().Be(despesa.Pagamento);
        gravada.VinculosDesfeitos.Should().Equal((VinculoDesfeito)transacao.Id);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_PrevistaGravadaPeloVinculo_Deve_ManterALinhaPendenteERegistrarOVinculoDesfeito(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        MesReferencia mes)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaSimples prevista = await _api.PreverSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await _api.VincularComSucessoAsync(idUsuario, prevista, transacao.Id);

        await _api.DesfazerVinculoComSucessoAsync(idUsuario, prevista.Id.Value, transacao.Id.Value);

        DespesaSimples gravada = (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaSimples>())).Single();
        gravada.Id.Should().Be(prevista.Id);
        gravada.Pagamento.Status.Should().Be(StatusPagamento.Pendente);
        gravada.VinculosDesfeitos.Should().Equal((VinculoDesfeito)transacao.Id);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_PrevistaNaoGravada_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        MesReferencia mes)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        DespesaSimples prevista = await _api.PreverSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);

        using HttpResponseMessage resposta = await _api.DesfazerVinculoAsync(idUsuario, prevista.Id.Value, transacao.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_VinculadaPeloAgente_Deve_VoltarParaPendenteEManterORegistroAutomatico(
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

        using HttpResponseMessage resposta = await _api.DesfazerVinculoAsync(idUsuario, despesa.Id.Value, transacao.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        DespesaSimples gravada = (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaSimples>())).Single();
        gravada.Pagamento.Should().Be(despesa.Pagamento);
        gravada.VinculosDesfeitos.Should().Equal((VinculoDesfeito)transacao.Id);
        gravada.VinculosAutomaticos.Should().Equal(registro);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_ParcelaCobrada_Deve_TirarSoACobrancaDelaERegistrarOVinculoDesfeito(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        await _api.VincularComSucessoAsync(idUsuario, despesa, transacao.Id);

        using HttpResponseMessage resposta = await _api.DesfazerVinculoAsync(idUsuario, despesa.Id.Value, transacao.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        DespesaParcelada gravada = (await _api.ObterParceladasAsync()).Single();
        gravada.Parcelas.Should().BeEquivalentTo(despesa.Parcelas);
        gravada.TransacoesCobranca.Should().BeEmpty();
        gravada.VinculosDesfeitos.Should().Equal((VinculoDesfeito)transacao.Id);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_AdiadaCobrada_Deve_TirarACobrancaERegistrarOVinculoDesfeito(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);
        DespesaAdiada despesa = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraAVista);

        using HttpResponseMessage resposta = await _api.DesfazerVinculoAsync(idUsuario, despesa.Id.Value, transacao.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        DespesaAdiada gravada = (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>()))
            .Single(d => d.Id == despesa.Id);
        gravada.Cobranca.Should().BeNull();
        gravada.Pagamento.Should().Be(despesa.Pagamento);
        gravada.VinculosDesfeitos.Should().Equal((VinculoDesfeito)transacao.Id);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_CompraNaoCobrouADespesa_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);

        using HttpResponseMessage resposta = await _api.DesfazerVinculoAsync(idUsuario, despesa.Id.Value, transacao.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_SaidaNaoPagouADespesa_Deve_RetornarNaoEncontrado(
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

        using HttpResponseMessage resposta = await _api.DesfazerVinculoAsync(idUsuario, despesa.Id.Value, transacao.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_TransacaoNaoExiste_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        Guid idTransacao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();

        using HttpResponseMessage resposta = await _api.DesfazerVinculoAsync(idUsuario, despesa.Id.Value, idTransacao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_DespesaNaoExiste_Deve_RetornarNaoEncontrado(CadastrarUsuarioRequest cadastro, Guid idDespesa, Guid idTransacao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.DesfazerVinculoAsync(idUsuario, idDespesa, idTransacao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_DespesaDeOutroUsuario_Deve_RetornarNaoEncontradoSemDesfazer(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        FaturaDeTeste fatura)
    {
        Guid idOutro = await _api.CadastrarUsuarioAsync(outroCadastro);
        await _api.ResolverEImportarFaturaAsync(idOutro, fatura);
        DespesaParcelada despesaDoOutro = (await _api.ObterParceladasAsync()).Single();
        Transacao transacaoDoOutro = await _api.ObterTransacaoAsync(idOutro, fatura.CompraParcelada);
        await _api.VincularComSucessoAsync(idOutro, despesaDoOutro, transacaoDoOutro.Id);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.DesfazerVinculoAsync(idUsuario, despesaDoOutro.Id.Value, transacaoDoOutro.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.ObterParceladasAsync())
            .Single()
            .Parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Numero)
            .Cobranca!.IdTransacao.Should().Be(transacaoDoOutro.Id);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_AdiadaPagaPelaFatura_Deve_RetornarConflitoEManterACobranca(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);
        DespesaAdiada despesa = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Transacao compra = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraAVista);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, despesa.IdCartao, despesa.MesReferencia));

        using HttpResponseMessage resposta = await _api.DesfazerVinculoAsync(idUsuario, despesa.Id.Value, compra.Id.Value);

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>()))
            .Single(d => d.Id == despesa.Id)
            .Cobranca!.IdTransacao.Should().Be(compra.Id);
    }

    [Theory, ApiAutoData]
    public async Task Delete_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.DesfazerVinculoAsync(idUsuario, Guid.Empty, Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("idDespesa", "idTransacao");
    }
}
