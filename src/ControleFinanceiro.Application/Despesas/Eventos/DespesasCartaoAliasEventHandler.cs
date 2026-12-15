using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Beneficiarios.Eventos;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using Microsoft.Extensions.Logging;

namespace ControleFinanceiro.Application.Despesas.Eventos;

/// <summary>
/// Cria as despesas do cartão que esperavam o alias novo do beneficiário, pelo <see cref="DespesasCartaoAliasAppService"/>.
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
            "Despesas do cartão do alias: {Adiadas} adiadas, {Parceladas} parceladas, {ParcelasLigadas} parcelas ligadas, {Pagas} pagas pela fatura, {FaturasVariasSaidas} faturas pagas por mais de uma saída.",
            criadas.DespesasAdiadas,
            criadas.DespesasParceladas,
            criadas.ParcelasLigadas,
            criadas.PagamentosFatura.DespesasPagas,
            criadas.PagamentosFatura.FaturasPagasPorVariasSaidas);
    }
}
