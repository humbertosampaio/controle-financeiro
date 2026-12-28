using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes.Eventos;
using Microsoft.Extensions.Logging;

namespace ControleFinanceiro.Application.Despesas.Eventos;

/// <summary>
/// Concilia a fatura importada: liga às parcelas as saídas parceladas, e as que tinham ficado sem parcela, pelo
/// <see cref="ConciliacaoParcelasAppService"/>, e depois os estornos às cobranças, pelo
/// <see cref="ConciliacaoEstornosAppService"/>. Um tratador só, porque a parcela precisa estar cobrada para ser estornada,
/// e a ordem entre tratadores não é garantida. Uma fatura com dois cartões gera dois eventos: o segundo não liga nada.
/// </summary>
public sealed class ConciliacaoFaturaEventHandler : IEventHandler<FaturaCartaoImportadaEvent>
{
    private readonly ConciliacaoParcelasAppService _conciliacaoParcelasAppService;
    private readonly ConciliacaoEstornosAppService _conciliacaoEstornosAppService;
    private readonly ILogger<ConciliacaoFaturaEventHandler> _logger;

    public ConciliacaoFaturaEventHandler(
        ConciliacaoParcelasAppService conciliacaoParcelasAppService,
        ConciliacaoEstornosAppService conciliacaoEstornosAppService,
        ILogger<ConciliacaoFaturaEventHandler> logger)
    {
        _conciliacaoParcelasAppService = conciliacaoParcelasAppService;
        _conciliacaoEstornosAppService = conciliacaoEstornosAppService;
        _logger = logger;
    }

    public async Task HandleAsync(FaturaCartaoImportadaEvent evento, CancellationToken ct)
    {
        ConciliacaoParcelas conciliacaoParcelas = await _conciliacaoParcelasAppService.ConciliarAsync(evento.IdUsuario, ct);
        ConciliacaoEstornos conciliacaoEstornos = await _conciliacaoEstornosAppService.ConciliarAsync(evento.IdUsuario, despesasNovas: [], ct);

        _logger.LogInformation(
            "Conciliação da fatura: {ParcelasVinculadas} parcelas vinculadas, {SemParcela} sem parcela, {EstornosLigados} estornos ligados, {SemCobranca} sem cobrança.",
            conciliacaoParcelas.Vinculadas.Count,
            conciliacaoParcelas.SemParcela.Count,
            conciliacaoEstornos.Ligados.Count,
            conciliacaoEstornos.SemCobranca.Count);
    }
}
