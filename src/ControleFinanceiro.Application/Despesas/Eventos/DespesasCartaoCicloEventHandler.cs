using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Cartoes.Eventos;
using ControleFinanceiro.Domain.Despesas;
using Microsoft.Extensions.Logging;

namespace ControleFinanceiro.Application.Despesas.Eventos;

/// <summary>
/// Leva o ciclo corrigido do cartão às despesas dele que nenhuma fatura importada trouxe, pelo
/// <see cref="DespesasCartaoCicloAppService"/>, e depois registra os estornos e liga as compras às recorrentes, pelo
/// <see cref="LigacaoRecorrenteAppService"/>: com o ciclo novo, o cartão da recorrente pode passar a sair na mesma fatura que
/// trouxe a compra. Uma correção que alcança vários finais da mesma fatura gera um evento por final. O log leva só as contagens.
/// </summary>
public sealed class DespesasCartaoCicloEventHandler : IEventHandler<CicloFaturaCartaoAlteradoEvent>
{
    private readonly DespesasCartaoCicloAppService _despesasCartaoCicloAppService;
    private readonly LigacaoRecorrenteAppService _ligacaoRecorrenteAppService;
    private readonly ILogger<DespesasCartaoCicloEventHandler> _logger;

    public DespesasCartaoCicloEventHandler(
        DespesasCartaoCicloAppService despesasCartaoCicloAppService,
        LigacaoRecorrenteAppService ligacaoRecorrenteAppService,
        ILogger<DespesasCartaoCicloEventHandler> logger)
    {
        _despesasCartaoCicloAppService = despesasCartaoCicloAppService;
        _ligacaoRecorrenteAppService = ligacaoRecorrenteAppService;
        _logger = logger;
    }

    public async Task HandleAsync(CicloFaturaCartaoAlteradoEvent evento, CancellationToken ct)
    {
        ReprojecaoDespesasCartao reprojecao = await _despesasCartaoCicloAppService.ReprojetarAsync(evento.IdUsuario, evento.IdCartao, ct);
        LigacaoRecorrenteDto ligacao = await _ligacaoRecorrenteAppService.RegistrarEstornosELigarAsync(evento.IdUsuario, despesasNovas: [], ct);

        _logger.LogInformation(
            "Reprojeção das despesas do cartão no ciclo corrigido: {Parceladas} parceladas, {Adiadas} adiadas, {EstornosComCobranca} estornos com cobrança, {Ligadas} compras ligadas às recorrentes.",
            reprojecao.Parceladas.Count,
            reprojecao.Adiadas.Count,
            ligacao.EstornosComCobranca,
            ligacao.ComprasLigadas);
    }
}
