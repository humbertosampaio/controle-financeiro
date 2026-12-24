using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Application.Despesas;

/// <summary>
/// Liga os estornos de todas as faturas já importadas às cobranças que eles devolveram, pelo
/// <see cref="ConciliacaoEstornosService"/>, e grava. Só as despesas mudam, e chamar de novo não muda o que já foi ligado.
/// </summary>
public sealed class ConciliacaoEstornosAppService
{
    private readonly IDespesaRepository _despesaRepository;
    private readonly IImportacaoFaturaRepository _importacaoFaturaRepository;
    private readonly ITransacaoCartaoRepository _transacaoCartaoRepository;
    private readonly IUnitOfWork _unitOfWork;

    public ConciliacaoEstornosAppService(
        IDespesaRepository despesaRepository,
        IImportacaoFaturaRepository importacaoFaturaRepository,
        ITransacaoCartaoRepository transacaoCartaoRepository,
        IUnitOfWork unitOfWork)
    {
        _despesaRepository = despesaRepository;
        _importacaoFaturaRepository = importacaoFaturaRepository;
        _transacaoCartaoRepository = transacaoCartaoRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<ConciliacaoEstornos> ConciliarAsync(IdUsuario idUsuario, CancellationToken ct)
    {
        IReadOnlyList<ImportacaoFatura> importacoes = await _importacaoFaturaRepository.ListarAsync(ct);

        List<TransacaoCartao> transacoesFaturas = [];
        foreach (MesReferencia mes in importacoes.Select(i => i.MesVencimento).Distinct())
            transacoesFaturas.AddRange(await _transacaoCartaoRepository.ListarFaturaEmAsync(mes, ct));

        IdTransacao[] idsCompras = transacoesFaturas.Where(t => t.EhSaida).Select(t => t.Id).ToArray();
        IReadOnlyList<Despesa> despesasCobradas = await _despesaRepository.ListarCobradasPorAsync(idsCompras, ct);

        ConciliacaoEstornos conciliacao = ConciliacaoEstornosService.Conciliar(idUsuario, transacoesFaturas, despesasCobradas);

        await _unitOfWork.CommitAsync(ct);

        return conciliacao;
    }
}
