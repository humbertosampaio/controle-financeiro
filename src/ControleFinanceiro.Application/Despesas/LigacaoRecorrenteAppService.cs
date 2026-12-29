using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Application.Despesas;

/// <summary>
/// Registra os estornos nas cobranças, pelo <see cref="ConciliacaoEstornosAppService"/>, e depois liga às recorrentes no crédito
/// as compras de todas as faturas já importadas, pelo <see cref="LigacaoRecorrenteService"/>. As duas etapas ficam juntas porque
/// a compra devolvida não pode ser ligada, e o evento da recorrente ou do ciclo pode ser tratado antes do evento da fatura que
/// trouxe o estorno. Só as despesas mudam, e chamar de novo não muda o que já foi estornado ou ligado.
/// </summary>
public sealed class LigacaoRecorrenteAppService
{
    private readonly IDespesaRecorrenteRepository _despesaRecorrenteRepository;
    private readonly ICartaoRepository _cartaoRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly IImportacaoFaturaRepository _importacaoFaturaRepository;
    private readonly ConciliacaoEstornosAppService _conciliacaoEstornosAppService;

    public LigacaoRecorrenteAppService(
        IDespesaRecorrenteRepository despesaRecorrenteRepository,
        ICartaoRepository cartaoRepository,
        IDespesaRepository despesaRepository,
        IImportacaoFaturaRepository importacaoFaturaRepository,
        ConciliacaoEstornosAppService conciliacaoEstornosAppService)
    {
        _despesaRecorrenteRepository = despesaRecorrenteRepository;
        _cartaoRepository = cartaoRepository;
        _despesaRepository = despesaRepository;
        _importacaoFaturaRepository = importacaoFaturaRepository;
        _conciliacaoEstornosAppService = conciliacaoEstornosAppService;
    }

    /// <param name="despesasNovas">As despesas criadas no mesmo processo, que o banco ainda não tem.</param>
    public async Task<LigacaoRecorrenteDto> RegistrarEstornosELigarAsync(
        IdUsuario idUsuario,
        IReadOnlyCollection<Despesa> despesasNovas,
        CancellationToken ct)
    {
        ConciliacaoEstornos conciliacaoEstornos = await _conciliacaoEstornosAppService.ConciliarAsync(idUsuario, despesasNovas, ct);

        IReadOnlyList<DespesaRecorrente> recorrentes = await _despesaRecorrenteRepository.ListarAsync(ct);
        CartoesUsuario cartoes = await _cartaoRepository.ListarAsync(ct);
        IReadOnlyList<DespesaAdiada> adiadas = await _despesaRepository.ListarAdiadasAsync(ct);
        IReadOnlyList<ImportacaoFatura> importacoesFatura = await _importacaoFaturaRepository.ListarAsync(ct);

        IReadOnlyList<DespesaAdiada> ligadas = LigacaoRecorrenteService.LigarCompras(
            idUsuario,
            recorrentes,
            cartoes,
            [.. adiadas, .. despesasNovas.OfType<DespesaAdiada>()],
            importacoesFatura);

        return new LigacaoRecorrenteDto(conciliacaoEstornos.ComCobranca.Count, conciliacaoEstornos.SemCobranca.Count, ligadas.Count);
    }
}
