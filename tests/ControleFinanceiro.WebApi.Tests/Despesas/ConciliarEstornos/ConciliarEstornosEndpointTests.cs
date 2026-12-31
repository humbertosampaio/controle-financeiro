using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.WebApi.Endpoints.Despesas.ConciliarEstornos;
using ControleFinanceiro.WebApi.Endpoints.Despesas.ListarDoMes;
using ControleFinanceiro.WebApi.Endpoints.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.ListarDoMes;
using ControleFinanceiro.WebApi.Tests.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Despesas.ConciliarEstornos;

/// <summary>
/// A fatura importada e ainda não tratada pelo worker: quem registra o estorno da compra é a rota. O
/// <see cref="FaturaDeTeste.Estorno"/>, que não devolve compra nenhuma, continua sempre sem cobrança.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class ConciliarEstornosEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ConciliarEstornosEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturasDeDoisMesesComEstorno_Deve_EstornarADespesaDeCadaCompra(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        TextoObrigatorio textoCompraSeguinte)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura.ComEstornoIntegral(fatura.CompraAVista));
        LancamentoCartao compraSeguinte = fatura.MontarCompraAVista(textoCompraSeguinte);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura.NaFaturaSeguinteComCompraEstornada(compraSeguinte));
        Transacao estorno = await _api.ObterTransacaoAsync(idUsuario, FaturaDeTeste.MontarEstornoIntegral(fatura.CompraAVista));
        Transacao estornoSeguinte = await _api.ObterTransacaoAsync(idUsuario, FaturaDeTeste.MontarEstornoIntegral(compraSeguinte));

        ConciliarEstornosResponse corpo = await _api.ConciliarEstornosComSucessoAsync(idUsuario);

        corpo.Should().Be(new ConciliarEstornosResponse(ComCobranca: 2, SemCobranca: 1));
        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>()))
            .Count(d => d.Pagamento.Status == StatusPagamento.Estornado).Should().Be(2);
        (await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista)).Cobranca!.IdTransacaoEstorno.Should().Be(estorno.Id);
        (await _api.ObterAdiadaDaCompraAsync(idUsuario, compraSeguinte)).Cobranca!.IdTransacaoEstorno.Should().Be(estornoSeguinte.Id);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_ChamadaDeNovo_Deve_NaoRegistrarNemMudarOBanco(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura.ComEstornoIntegral(fatura.CompraAVista));
        await _api.ConciliarEstornosComSucessoAsync(idUsuario);
        List<Despesa> despesasConciliadas = await _api.ObterTodosAsync(db => db.Despesas);

        ConciliarEstornosResponse corpo = await _api.ConciliarEstornosComSucessoAsync(idUsuario);

        corpo.Should().Be(new ConciliarEstornosResponse(ComCobranca: 0, SemCobranca: 1));
        (await _api.ObterTodosAsync(db => db.Despesas)).Should().BeEquivalentTo(despesasConciliadas);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_FaturaJaPaga_Deve_EstornarADespesaEManterAsOutrasPagas(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura.ComEstornoIntegral(fatura.CompraAVista));
        DespesaAdiada despesaPaga = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, despesaPaga.IdCartao, despesaPaga.MesReferencia));

        await _api.ConciliarEstornosComSucessoAsync(idUsuario);

        (await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista)).Pagamento.Status.Should().Be(StatusPagamento.Estornado);
        IReadOnlyList<ListarDespesasDoMesResponse.Despesa> adiadas = (await _api.ListarDespesasMesAsync(idUsuario, despesaPaga.MesReferencia))
            .Where(d => d.Parcela is null)
            .ToList();
        ListarDespesasDoMesResponse.Despesa despesaEstornada = adiadas.Single(d => d.Id == despesaPaga.Id.Value);
        despesaEstornada.StatusPagamento.Should().Be(StatusPagamento.Estornado);
        despesaEstornada.IdTransacao.Should().BeNull();
        adiadas.Where(d => d.Id != despesaPaga.Id.Value)
            .Should().HaveCount(fatura.ComprasAVista.Count - 1)
            .And.OnlyContain(d => d.StatusPagamento == StatusPagamento.Pago && d.IdTransacao == saida.Id.Value);
    }

    [Fact]
    public async Task Post_Quando_IdUsuarioVazio_Deve_RetornarErroNoIdUsuario()
    {
        using HttpResponseMessage resposta = await _api.ConciliarEstornosAsync(Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("idUsuario");
    }
}
