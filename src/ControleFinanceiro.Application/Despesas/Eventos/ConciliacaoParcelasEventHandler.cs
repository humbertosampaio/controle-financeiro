using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes.Eventos;
using Microsoft.Extensions.Logging;

namespace ControleFinanceiro.Application.Despesas.Eventos;

/// <summary>
/// Liga às parcelas as saídas parceladas da fatura importada, e as que tinham ficado sem parcela, pelo
/// <see cref="ConciliacaoParcelasAppService"/>. Uma fatura com dois cartões gera dois eventos: o segundo não liga nada.
/// </summary>
public sealed class ConciliacaoParcelasEventHandler : IEventHandler<FaturaCartaoImportadaEvent>
{
    private readonly ConciliacaoParcelasAppService _conciliacaoParcelasAppService;
    private readonly ILogger<ConciliacaoParcelasEventHandler> _logger;

    public ConciliacaoParcelasEventHandler(
        ConciliacaoParcelasAppService conciliacaoParcelasAppService,
        ILogger<ConciliacaoParcelasEventHandler> logger)
    {
        _conciliacaoParcelasAppService = conciliacaoParcelasAppService;
        _logger = logger;
    }

    public async Task HandleAsync(FaturaCartaoImportadaEvent evento, CancellationToken ct)
    {
        ConciliacaoParcelas conciliacao = await _conciliacaoParcelasAppService.ConciliarAsync(evento.IdUsuario, ct);

        _logger.LogInformation(
            "Conciliação das parcelas: {Vinculadas} vinculadas, {SemParcela} sem parcela.",
            conciliacao.Vinculadas,
            conciliacao.SemParcela);
    }
}
