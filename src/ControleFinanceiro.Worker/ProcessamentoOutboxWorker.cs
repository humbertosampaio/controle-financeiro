using ControleFinanceiro.Infrastructure.Persistence.Outbox;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Options;

namespace ControleFinanceiro.Worker;

/// <summary>
/// Trata as mensagens pendentes do outbox a cada <see cref="OpcoesProcessamentoOutbox.Intervalo"/>, a primeira volta já na
/// subida. Cada mensagem tem o seu escopo de DI, e uma volta para na primeira falha, que espera a próxima.
/// </summary>
internal sealed class ProcessamentoOutboxWorker : BackgroundService
{
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly OpcoesProcessamentoOutbox _opcoes;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ProcessamentoOutboxWorker> _logger;

    public ProcessamentoOutboxWorker(
        IServiceScopeFactory serviceScopeFactory,
        IOptions<OpcoesProcessamentoOutbox> opcoes,
        TimeProvider timeProvider,
        ILogger<ProcessamentoOutboxWorker> logger)
    {
        _serviceScopeFactory = serviceScopeFactory;
        _opcoes = opcoes.Value;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(_opcoes.Intervalo, _timeProvider);

        do
        {
            await ProcessarPendentesAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>A exceção de uma volta, como o banco fora do ar, é logada e não derruba o processo.</summary>
    private async Task ProcessarPendentesAsync(CancellationToken ct)
    {
        try
        {
            while (await ProcessarEmEscopoNovoAsync(ct))
            {
                // Trata a próxima até não haver pendente ou até a primeira falha.
            }
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            _logger.LogError(excecao, "A volta do processamento do outbox falhou.");
        }
    }

    private async Task<bool> ProcessarEmEscopoNovoAsync(CancellationToken ct)
    {
        await using AsyncServiceScope escopo = _serviceScopeFactory.CreateAsyncScope();
        ProcessadorOutbox processadorOutbox = escopo.ServiceProvider.GetRequiredService<ProcessadorOutbox>();

        Result<bool> processamento = await processadorOutbox.ProcessarProximaAsync(_opcoes.TentativasMaximas, ct);

        return processamento.IsSuccess && processamento.Value;
    }
}
