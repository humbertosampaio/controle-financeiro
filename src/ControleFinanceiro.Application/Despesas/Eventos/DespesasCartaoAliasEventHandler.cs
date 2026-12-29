using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Beneficiarios.Eventos;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using Microsoft.Extensions.Logging;

namespace ControleFinanceiro.Application.Despesas.Eventos;

/// <summary>
/// Cria as despesas do cartão que esperavam o alias novo do beneficiário, e as parceladas que faltam aos outros aliases
/// dele, pelo <see cref="DespesasCartaoAliasAppService"/>.
/// O log leva só as contagens, nunca o texto do alias.
/// </summary>
public sealed class DespesasCartaoAliasEventHandler : IEventHandler<AliasBeneficiarioAdicionadoEvent>
{
    private readonly DespesasCartaoAliasAppService _despesasCartaoAliasAppService;
    private readonly ILogger<DespesasCartaoAliasEventHandler> _logger;

    public DespesasCartaoAliasEventHandler(
        DespesasCartaoAliasAppService despesasCartaoAliasAppService,
        ILogger<DespesasCartaoAliasEventHandler> logger)
    {
        _despesasCartaoAliasAppService = despesasCartaoAliasAppService;
        _logger = logger;
    }

    public async Task HandleAsync(AliasBeneficiarioAdicionadoEvent evento, CancellationToken ct)
    {
        DespesasCartaoAliasDto criadas = await _despesasCartaoAliasAppService.CriarAsync(
            evento.IdUsuario,
            evento.IdBeneficiario,
            (Alias)evento.TextoAlias,
            ct);

        _logger.LogInformation(
            "Despesas do cartão criadas pelo alias novo do beneficiário: {Adiadas} adiadas, {Parceladas} parceladas, {ParcelasVinculadas} parcelas vinculadas, {EstornosComCobranca} estornos com cobrança, {Ligadas} compras ligadas às recorrentes, {Pagas} pagas pela fatura.",
            criadas.DespesasAdiadas,
            criadas.DespesasParceladas,
            criadas.ParcelasVinculadas,
            criadas.EstornosComCobranca,
            criadas.ComprasLigadas,
            criadas.PagamentosFatura.DespesasPagas);
    }
}
