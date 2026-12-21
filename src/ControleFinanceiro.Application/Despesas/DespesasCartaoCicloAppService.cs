using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Application.Despesas;

/// <summary>
/// Leva o ciclo atual do cartão às despesas dele que nenhuma fatura importada trouxe, pelo
/// <see cref="ReprojecaoDespesasCartaoService"/>, num commit só. Altera só despesas. Chamar de novo não muda nada: as
/// despesas já seguem o ciclo.
/// </summary>
public sealed class DespesasCartaoCicloAppService
{
    private readonly ICartaoRepository _cartaoRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly IDespesaRecorrenteRepository _despesaRecorrenteRepository;
    private readonly IImportacaoFaturaRepository _importacaoFaturaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public DespesasCartaoCicloAppService(
        ICartaoRepository cartaoRepository,
        IDespesaRepository despesaRepository,
        IDespesaRecorrenteRepository despesaRecorrenteRepository,
        IImportacaoFaturaRepository importacaoFaturaRepository,
        IUnitOfWork unitOfWork)
    {
        _cartaoRepository = cartaoRepository;
        _despesaRepository = despesaRepository;
        _despesaRecorrenteRepository = despesaRecorrenteRepository;
        _importacaoFaturaRepository = importacaoFaturaRepository;
        _unitOfWork = unitOfWork;
    }

    /// <summary>Não faz nada quando o cartão não existe mais.</summary>
    public async Task<ReprojecaoDespesasCartao> ReprojetarAsync(IdUsuario idUsuario, IdCartao idCartao, CancellationToken ct)
    {
        CartoesUsuario cartoes = await _cartaoRepository.ListarAsync(ct);
        if (cartoes.Obter(idCartao).HasNoValue)
            return ReprojecaoDespesasCartao.Nenhuma;

        IReadOnlyList<ImportacaoFatura> importacoesFatura = await _importacaoFaturaRepository.ListarAsync(ct);
        IReadOnlyList<DespesaParcelada> parceladas = await _despesaRepository.ListarParceladasAsync(ct);
        IReadOnlyList<DespesaAdiada> adiadas = await _despesaRepository.ListarAdiadasAsync(ct);
        IReadOnlyList<DespesaRecorrente> recorrentes = await _despesaRecorrenteRepository.ListarAsync(ct);

        ReprojecaoDespesasCartao reprojecao = ReprojecaoDespesasCartaoService.Reprojetar(
            idUsuario,
            idCartao,
            cartoes,
            importacoesFatura,
            parceladas,
            adiadas,
            recorrentes);

        await _unitOfWork.CommitAsync(ct);

        return reprojecao;
    }
}
