using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace ControleFinanceiro.Worker.Tests;

/// <summary>
/// O laço do worker, sem banco: o <see cref="IUnitOfWork"/> é um dublê, e a conexão configurada nunca é aberta. O
/// processamento com o banco de verdade está nos testes de integração, em <c>WebApi.Tests/Eventos/</c>.
/// </summary>
public sealed class ProcessamentoOutboxWorkerTests
{
    /// <summary>O intervalo do laço do worker, curto para a segunda volta vir logo.</summary>
    private const string IntervaloCurto = "00:00:00.100";

    /// <summary>Quanto o teste espera o laço do worker dar as voltas.</summary>
    private static readonly TimeSpan _prazoWorker = TimeSpan.FromSeconds(10);

    /// <summary>De quanto em quanto tempo o teste confere as voltas enquanto espera o worker.</summary>
    private static readonly TimeSpan _intervaloConferencia = TimeSpan.FromMilliseconds(50);

    [Fact]
    public async Task ProcessamentoOutboxWorker_Quando_VoltaLanca_Deve_SeguirParaAProximaVolta()
    {
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork
            .BeginTransactionAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("O banco do dublê está fora do ar."));
        await using ServiceProvider servicos = MontarServicos(unitOfWork);
        IHostedService worker = servicos.GetServices<IHostedService>().Single();

        await worker.StartAsync(CancellationToken.None);
        int voltas = await EsperarVoltasAsync(unitOfWork, quantidade: 2);
        await worker.StopAsync(CancellationToken.None);

        voltas.Should().BeGreaterThanOrEqualTo(2);
    }

    private static ServiceProvider MontarServicos(IUnitOfWork unitOfWork)
    {
        IConfiguration configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:controlefinanceiro"] = "Host=localhost;Database=nunca-aberto",
                [$"{OpcoesProcessamentoOutbox.Secao}:{nameof(OpcoesProcessamentoOutbox.Intervalo)}"] = IntervaloCurto,
            })
            .Build();

        ServiceCollection servicos = new();
        servicos
            .AddLogging()
            .AddInfrastructurePersistence(configuracao)
            .AddWorker(configuracao)
            .Replace(ServiceDescriptor.Singleton(unitOfWork));

        return servicos.BuildServiceProvider();
    }

    /// <summary>Quantas voltas abriram a transação, assim que chegar à quantidade, com um prazo.</summary>
    private static async Task<int> EsperarVoltasAsync(IUnitOfWork unitOfWork, int quantidade)
    {
        using CancellationTokenSource prazo = new(_prazoWorker);
        while (unitOfWork.ReceivedCalls().Count() < quantidade && !prazo.IsCancellationRequested)
            await Task.Delay(_intervaloConferencia, CancellationToken.None);

        return unitOfWork.ReceivedCalls().Count();
    }
}
