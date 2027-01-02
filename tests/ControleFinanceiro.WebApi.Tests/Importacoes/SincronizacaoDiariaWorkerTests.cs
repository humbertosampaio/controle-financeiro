extern alias worker;

using ControleFinanceiro.Application;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Infrastructure.Pluggy;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http.Resilience;
using System.Net;
using worker::ControleFinanceiro.Worker;
using worker::ControleFinanceiro.Worker.OpenFinance;

namespace ControleFinanceiro.WebApi.Tests.Importacoes;

/// <summary>
/// A sincronização diária pelo worker, com a Pluggy simulada e o relógio da API. Cada caso monta o worker com o usuário
/// cadastrado nele e inicia só o laço da sincronização.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class SincronizacaoDiariaWorkerTests : IAsyncLifetime
{
    /// <summary>O prazo para a primeira volta terminar.</summary>
    private static readonly TimeSpan _prazoWorker = TimeSpan.FromSeconds(10);

    /// <summary>A espera entre uma conferência e a seguinte, enquanto o prazo não acaba.</summary>
    private static readonly TimeSpan _intervaloConferencia = TimeSpan.FromMilliseconds(100);

    private readonly ApiComPostgresFixture _api;

    public SincronizacaoDiariaWorkerTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task SincronizacaoDiariaWorker_Quando_Iniciado_Deve_GravarAsTransacoesDaConta(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extrato);
        int quantidadeLancamentos = extrato.Completo().Lancamentos.Count;
        using IHost host = MontarWorker(idUsuario);
        IHostedService worker = ObterWorker(host);

        await worker.StartAsync(CancellationToken.None);
        List<TransacaoConta> transacoes = await EsperarTransacoesAsync(quantidadeLancamentos);
        await worker.StopAsync(CancellationToken.None);

        transacoes.Should().HaveCount(quantidadeLancamentos);
    }

    [Theory, ApiAutoData]
    public async Task SincronizacaoDiariaWorker_Quando_ListagemConexoesIndisponivel_Deve_SeguirDePeSemGravar(
        CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderPrimeiraConexaoComFalhaAsync(HttpStatusCode.ServiceUnavailable);
        using IHost host = MontarWorker(idUsuario);
        BackgroundService worker = ObterWorker(host);

        await worker.StartAsync(CancellationToken.None);
        await EsperarPedidoPluggyAsync();
        await worker.StopAsync(CancellationToken.None);

        worker.ExecuteTask!.IsFaulted.Should().BeFalse();
        await _api.DeveEstarSemImportacaoAsync();
    }

    /// <summary>
    /// O worker apontado para o Postgres do container e para a Pluggy simulada, com o relógio da API e o
    /// <paramref name="idUsuario"/> nas opções, como o <c>MontarWorkerComTracesNoSeq</c>. O host não é iniciado: o teste
    /// inicia só o laço da sincronização.
    /// </summary>
    private IHost MontarWorker(Guid idUsuario)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Testes",
        });
        ApiComPostgresFixture.UsarPluggyFicticia(builder.Configuration, _api.PluggySimulada.Url);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:controlefinanceiro"] = _api.ConexaoDoContainer,
            [$"{SincronizacaoDiariaOptions.Secao}:{nameof(SincronizacaoDiariaOptions.IdUsuario)}"] = idUsuario.ToString(),
        });

        builder.Services
            .AddApplication()
            .AddInfrastructurePersistence(builder.Configuration)
            .AddInfrastructurePluggy()
            .AddWorker()
            .AddTransient<TimeProvider>(_ => _api.Relogio)
            // Como na API dos testes: as repetições dos 5xx continuam, sem a espera entre elas.
            .ConfigureAll<HttpStandardResilienceOptions>(opcoes => opcoes.Retry.Delay = TimeSpan.Zero);

        return builder.Build();
    }

    private static SincronizacaoDiariaWorker ObterWorker(IHost host) =>
        host.Services.GetServices<IHostedService>().OfType<SincronizacaoDiariaWorker>().Single();

    private async Task<List<TransacaoConta>> EsperarTransacoesAsync(int quantidade)
    {
        using CancellationTokenSource prazo = new(_prazoWorker);
        List<TransacaoConta> transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>());
        while (transacoes.Count < quantidade && !prazo.IsCancellationRequested)
        {
            await Task.Delay(_intervaloConferencia, CancellationToken.None);
            transacoes = await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>());
        }

        return transacoes;
    }

    private async Task EsperarPedidoPluggyAsync()
    {
        using CancellationTokenSource prazo = new(_prazoWorker);
        while ((await _api.PluggySimulada.Administracao.GetRequestsAsync(CancellationToken.None)).Count == 0
            && !prazo.IsCancellationRequested)
        {
            await Task.Delay(_intervaloConferencia, CancellationToken.None);
        }
    }
}
