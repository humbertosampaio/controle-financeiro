using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Importacoes.Eventos;
using Microsoft.Extensions.Logging;

namespace ControleFinanceiro.Application.Transferencias.Eventos;

/// <summary>
/// Identifica as transferências entre contas próprias depois de cada extrato importado, pelo
/// <see cref="IdentificacaoTransferenciasPropriasAppService"/>. Olha todas as contas, e não só a do evento, porque a outra
/// transação do par pode ter chegado em outra importação. O log leva só as contagens.
/// </summary>
public sealed class IdentificacaoTransferenciasPropriasEventHandler : IEventHandler<ExtratoContaImportadoEvent>
{
    private readonly IdentificacaoTransferenciasPropriasAppService _identificacaoTransferenciasPropriasAppService;
    private readonly ILogger<IdentificacaoTransferenciasPropriasEventHandler> _logger;

    public IdentificacaoTransferenciasPropriasEventHandler(
        IdentificacaoTransferenciasPropriasAppService identificacaoTransferenciasPropriasAppService,
        ILogger<IdentificacaoTransferenciasPropriasEventHandler> logger)
    {
        _identificacaoTransferenciasPropriasAppService = identificacaoTransferenciasPropriasAppService;
        _logger = logger;
    }

    public async Task HandleAsync(ExtratoContaImportadoEvent evento, CancellationToken ct)
    {
        IdentificacaoTransferenciasPropriasDto identificacao = await _identificacaoTransferenciasPropriasAppService.IdentificarAsync(ct);

        _logger.LogInformation(
            "Transferências entre contas próprias: {QuantidadeTransferenciasRegistradas} registradas, {QuantidadeCandidatosInconclusivos} candidatos inconclusivos.",
            identificacao.QuantidadeTransferenciasRegistradas,
            identificacao.QuantidadeCandidatosInconclusivos);
    }
}
