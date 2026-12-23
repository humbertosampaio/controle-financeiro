using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.WebApi.Endpoints.Despesas.ConciliarParcelas;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Despesas.ConciliarParcelas;

[Collection(ApiCollection.Nome)]
public sealed class ConciliarParcelasEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ConciliarParcelasEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Post_Quando_ParcelaImportada_Deve_VincularSoAParcelaDoMesmoNumero(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);

        ConciliarParcelasResponse corpo = await _api.ConciliarComSucessoAsync(idUsuario);

        corpo.Should().Be(new ConciliarParcelasResponse(Vinculadas: 1, SemParcela: 0));
        DespesaParcelada gravada = (await _api.ObterParceladasAsync()).Single();
        ParcelaDespesa cobrada = gravada.Parcelas.Single(p => p.TemCobranca);
        cobrada.NumeroParcela.Should().Be(fatura.Parcela.Numero);
        cobrada.Cobranca.Should().Be(new Cobranca(transacao.Id, transacao.ValorAbsoluto));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturaSeguinte_Deve_VincularAsDuasParcelasNaMesmaDespesa(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        await _api.ConciliarComSucessoAsync(idUsuario);
        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura.NaFaturaSeguinte());

        ConciliarParcelasResponse corpo = await _api.ConciliarComSucessoAsync(idUsuario);

        corpo.Should().Be(new ConciliarParcelasResponse(Vinculadas: 1, SemParcela: 0));
        (await _api.ObterParceladasAsync())
            .Single()
            .Parcelas
            .Where(p => p.TemCobranca)
            .Select(p => p.NumeroParcela)
            .Should().BeEquivalentTo([fatura.Parcela.Numero, fatura.ParcelaSeguinte.Numero]);
    }

    // O banco troca o texto da mesma compra entre faturas, e o texto novo é alias do mesmo beneficiário.
    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturaSeguinteComOutroTextoDoMesmoBeneficiario_Deve_VincularNaMesmaDespesa(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        TextoObrigatorio outroTexto)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        await _api.ConciliarComSucessoAsync(idUsuario);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        await _api.AtribuirAliasAsync(idUsuario, despesa.IdBeneficiario, outroTexto);
        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura.NaFaturaSeguinte(outroTexto));

        ConciliarParcelasResponse corpo = await _api.ConciliarComSucessoAsync(idUsuario);

        corpo.Should().Be(new ConciliarParcelasResponse(Vinculadas: 1, SemParcela: 0));
        (await _api.ObterParceladasAsync())
            .Should().ContainSingle()
            .Which.Parcelas
            .Where(p => p.TemCobranca)
            .Select(p => p.NumeroParcela)
            .Should().BeEquivalentTo([fatura.Parcela.Numero, fatura.ParcelaSeguinte.Numero]);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ComprasGemeas_Deve_UsarUmaTransacaoEmCadaDespesa(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Fatura gemea = fatura.ComCompraParceladaGemea();
        await _api.ResolverPendenciasFaturaAsync(idUsuario, gemea);
        await _api.ImportarFaturaComSucessoAsync(idUsuario, gemea);

        ConciliarParcelasResponse corpo = await _api.ConciliarComSucessoAsync(idUsuario);

        corpo.Should().Be(new ConciliarParcelasResponse(Vinculadas: 2, SemParcela: 0));
        List<DespesaParcelada> gemeas = await _api.ObterParceladasAsync();
        gemeas.Should().HaveCount(2);
        gemeas.SelectMany(d => d.TransacoesCobranca).Should().OnlyHaveUniqueItems().And.HaveCount(2);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ChamadaDeNovo_Deve_NaoVincularNemMudarOBanco(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        await _api.ConciliarComSucessoAsync(idUsuario);
        Pagamento[] pagamentos = (await _api.ObterParceladasAsync())
            .Single()
            .Parcelas
            .OrderBy(p => p.NumeroParcela)
            .Select(p => p.Pagamento)
            .ToArray();

        ConciliarParcelasResponse corpo = await _api.ConciliarComSucessoAsync(idUsuario);

        corpo.Should().Be(new ConciliarParcelasResponse(Vinculadas: 0, SemParcela: 0));
        (await _api.ObterParceladasAsync())
            .Single()
            .Parcelas
            .OrderBy(p => p.NumeroParcela)
            .Select(p => p.Pagamento)
            .Should().Equal(pagamentos);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_VinculoManualExistente_Deve_ManterOVinculo(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        await _api.VincularComSucessoAsync(idUsuario, despesa.Id.Value, transacao.Id.Value);

        ConciliarParcelasResponse corpo = await _api.ConciliarComSucessoAsync(idUsuario);

        corpo.Should().Be(new ConciliarParcelasResponse(Vinculadas: 0, SemParcela: 0));
        (await _api.ObterParceladasAsync()).Single().TransacoesCobranca.Should().Equal(transacao.Id);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_VinculoFoiDesfeito_Deve_NaoRefazer(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        await _api.ConciliarComSucessoAsync(idUsuario);
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        await _api.DesfazerVinculoComSucessoAsync(idUsuario, despesa.Id.Value, despesa.TransacoesCobranca.Single().Value);

        ConciliarParcelasResponse corpo = await _api.ConciliarComSucessoAsync(idUsuario);

        corpo.Should().Be(new ConciliarParcelasResponse(Vinculadas: 0, SemParcela: 1));
        (await _api.ObterParceladasAsync()).Single().TransacoesCobranca.Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_DoisUsuarios_Deve_ConciliarSoAsTransacoesDoUsuario(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        Guid idOutro = await _api.CadastrarEImportarFaturaAsync(outroCadastro, fatura);

        ConciliarParcelasResponse corpo = await _api.ConciliarComSucessoAsync(idUsuario);

        corpo.Vinculadas.Should().Be(1);
        List<DespesaParcelada> parceladas = await _api.ObterParceladasAsync();
        parceladas.Single(d => d.IdUsuario == IdUsuario.From(idUsuario)).TransacoesCobranca.Should().ContainSingle();
        parceladas.Single(d => d.IdUsuario == IdUsuario.From(idOutro)).TransacoesCobranca.Should().BeEmpty();
    }

    [Fact]
    public async Task Post_Quando_IdUsuarioVazio_Deve_RetornarErroNoIdUsuario()
    {
        using HttpResponseMessage resposta = await _api.ConciliarAsync(Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("idUsuario");
    }
}
