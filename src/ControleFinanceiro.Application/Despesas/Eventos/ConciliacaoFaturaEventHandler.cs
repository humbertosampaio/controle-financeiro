using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes.Eventos;
using Microsoft.Extensions.Logging;

namespace ControleFinanceiro.Application.Despesas.Eventos;

/// <summary>
/// Concilia a fatura importada: vincula às parcelas as saídas parceladas, e as que tinham ficado sem parcela, pelo
/// <see cref="ConciliacaoParcelasAppService"/>, e depois registra os estornos nas cobranças e liga as compras às recorrentes, pelo
/// <see cref="LigacaoRecorrenteAppService"/>. Um tratador só, porque a parcela precisa estar cobrada para ser estornada, e a ordem
/// entre tratadores não é garantida. Uma fatura com dois cartões gera dois eventos: o segundo não muda nada. O log leva só as
/// contagens.
/// </summary>
public sealed class ConciliacaoFaturaEventHandler : IEventHandler<FaturaCartaoImportadaEvent>
{
    private readonly ConciliacaoParcelasAppService _conciliacaoParcelasAppService;
    private readonly LigacaoRecorrenteAppService _ligacaoRecorrenteAppService;
    private readonly ILogger<ConciliacaoFaturaEventHandler> _logger;

    public ConciliacaoFaturaEventHandler(
        ConciliacaoParcelasAppService conciliacaoParcelasAppService,
        LigacaoRecorrenteAppService ligacaoRecorrenteAppService,
        ILogger<ConciliacaoFaturaEventHandler> logger)
    {
        _conciliacaoParcelasAppService = conciliacaoParcelasAppService;
        _ligacaoRecorrenteAppService = ligacaoRecorrenteAppService;
        _logger = logger;
    }

    public async Task HandleAsync(FaturaCartaoImportadaEvent evento, CancellationToken ct)
    {
        ConciliacaoParcelas conciliacaoParcelas = await _conciliacaoParcelasAppService.ConciliarAsync(evento.IdUsuario, ct);
        LigacaoRecorrenteDto ligacao = await _ligacaoRecorrenteAppService.RegistrarEstornosELigarAsync(evento.IdUsuario, despesasNovas: [], ct);

        _logger.LogInformation(
            "Conciliação da fatura: {ParcelasVinculadas} parcelas vinculadas, {SemParcela} sem parcela, {EstornosComCobranca} estornos com cobrança, {SemCobranca} sem cobrança, {Ligadas} compras ligadas às recorrentes.",
            conciliacaoParcelas.Vinculadas.Count,
            conciliacaoParcelas.SemParcela.Count,
            ligacao.EstornosComCobranca,
            ligacao.EstornosSemCobranca,
            ligacao.ComprasLigadas);
    }
}
