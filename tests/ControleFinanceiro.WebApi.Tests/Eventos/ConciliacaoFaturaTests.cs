using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Infrastructure.Persistence.Outbox;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.DependencyInjection;

namespace ControleFinanceiro.WebApi.Tests.Eventos;

/// <summary>A fatura com o estorno de uma parcela, conciliada quando o worker trata a mensagem da importação dela.</summary>
[Collection(ApiCollection.Nome)]
public sealed class ConciliacaoFaturaTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ConciliacaoFaturaTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task ProcessarProxima_Quando_FaturaComEstornoDaParcela_Deve_CobrarEstornarECancelarAsSeguintesNaMesmaMensagem(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await ImportarComEstornoDaParcelaAsync(cadastro, fatura);
        Transacao compra = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        Transacao estorno = await _api.ObterTransacaoAsync(idUsuario, FaturaDeTeste.MontarEstornoIntegral(fatura.CompraParcelada));

        await using AsyncServiceScope escopo = _api.ServicosWorker.CreateAsyncScope();
        Result<bool> processamento = await escopo.ServiceProvider
            .GetRequiredService<ProcessadorOutbox>()
            .ProcessarProximaAsync(ProcessamentoOutboxExtensions.FalhasMaximas, CancellationToken.None);

        processamento.Should().Succeed().Which.Should().BeTrue();
        DespesaParcelada gravada = (await _api.ObterParceladasAsync()).Single();
        ParcelaDespesa parcelaEstornada = gravada.Parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Numero);
        parcelaEstornada.Pagamento.Status.Should().Be(StatusPagamento.Estornado);
        parcelaEstornada.Cobranca!.IdTransacao.Should().Be(compra.Id);
        parcelaEstornada.Cobranca.IdTransacaoEstorno.Should().Be(estorno.Id);
        gravada.Parcelas
            .Where(p => p.NumeroParcela > fatura.Parcela.Numero)
            .Should().OnlyContain(p => p.Pagamento.Status == StatusPagamento.Cancelado);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_FaturaSeguinteCobraAParcelaCancelada_Deve_ReabrirAParcela(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await ImportarComEstornoDaParcelaAsync(cadastro, fatura);
        await _api.ProcessarOutboxAsync();
        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura.NaFaturaSeguinte());

        await _api.ProcessarOutboxAsync();

        IReadOnlyList<ParcelaDespesa> parcelas = (await _api.ObterParceladasAsync()).Single().Parcelas;
        parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Numero).Pagamento.Status.Should().Be(StatusPagamento.Estornado);
        ParcelaDespesa parcelaReaberta = parcelas.Single(p => p.NumeroParcela == fatura.ParcelaSeguinte.Numero);
        parcelaReaberta.Pagamento.Status.Should().Be(StatusPagamento.Pendente);
        parcelaReaberta.TemCobranca.Should().BeTrue();
    }

    /// <summary>
    /// A fatura com o estorno da parcela dela, importada depois de processadas as mensagens dos aliases: as pendentes são só
    /// as da fatura.
    /// </summary>
    private async Task<Guid> ImportarComEstornoDaParcelaAsync(CadastrarUsuarioRequest cadastro, FaturaDeTeste cenario)
    {
        FaturaOpenFinance fatura = cenario.ComEstornoIntegral(cenario.CompraParcelada);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverPendenciasFaturaAsync(idUsuario, fatura);
        await _api.ProcessarOutboxAsync();
        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura);

        return idUsuario;
    }
}
