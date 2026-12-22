using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Worker.Autenticacao;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Options;

namespace ControleFinanceiro.Worker.OpenFinance;

/// <summary>
/// Sincroniza o Open Finance a cada <see cref="SincronizacaoDiariaOptions.Intervalo"/>, a primeira já na subida, pelo
/// <see cref="SincronizacaoOpenFinanceAppService"/>, como o endpoint, no período padrão de cada origem e em nome do
/// <see cref="SincronizacaoDiariaOptions.IdUsuario"/>. Não há aprovação: é código determinístico, e não o modelo, que
/// decide gravar. O relato vai ao log pelo <see cref="RelatoSincronizacaoLog"/>.
/// </summary>
public sealed class SincronizacaoDiariaWorker : BackgroundService
{
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly SincronizacaoDiariaOptions _opcoes;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SincronizacaoDiariaWorker> _logger;

    public SincronizacaoDiariaWorker(
        IServiceScopeFactory serviceScopeFactory,
        IOptions<SincronizacaoDiariaOptions> opcoes,
        TimeProvider timeProvider,
        ILogger<SincronizacaoDiariaWorker> logger)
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
            await SincronizarAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>A exceção de uma volta, como o banco fora do ar, é logada e não derruba o processo.</summary>
    private async Task SincronizarAsync(CancellationToken ct)
    {
        try
        {
            await SincronizarEmEscopoNovoAsync(ct);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            _logger.LogError(excecao, "A volta da sincronização diária falhou.");
        }
    }

    /// <summary>Um escopo por sincronização, com o usuário definido antes de resolver o app service.</summary>
    private async Task SincronizarEmEscopoNovoAsync(CancellationToken ct)
    {
        await using AsyncServiceScope escopo = _serviceScopeFactory.CreateAsyncScope();
        IdUsuario idUsuario = IdUsuario.From(_opcoes.IdUsuario);
        escopo.ServiceProvider.GetRequiredService<UsuarioAtualEscopo>().Definir(idUsuario);
        SincronizacaoOpenFinanceAppService sincronizacaoOpenFinanceAppService =
            escopo.ServiceProvider.GetRequiredService<SincronizacaoOpenFinanceAppService>();

        await sincronizacaoOpenFinanceAppService
            .SincronizarAsync(idUsuario, Maybe<Periodo>.None, ct)
            .Match(
                sincronizacao => RelatoSincronizacaoLog.Registrar(_logger, sincronizacao),
                falha => RelatoSincronizacaoLog.Registrar(_logger, falha));
    }
}
