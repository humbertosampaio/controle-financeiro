using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Application.Despesas;

/// <summary>
/// Registra os estornos de todas as faturas já importadas nas cobranças que eles devolveram, pelo
/// <see cref="ConciliacaoEstornosService"/>. Só as despesas mudam, e chamar de novo não muda o que já foi registrado.
/// </summary>
public sealed class ConciliacaoEstornosAppService
{
    private readonly IDespesaRepository _despesaRepository;
    private readonly IImportacaoFaturaRepository _importacaoFaturaRepository;
    private readonly ITransacaoCartaoRepository _transacaoCartaoRepository;

    public ConciliacaoEstornosAppService(
        IDespesaRepository despesaRepository,
        IImportacaoFaturaRepository importacaoFaturaRepository,
        ITransacaoCartaoRepository transacaoCartaoRepository)
    {
        _despesaRepository = despesaRepository;
        _importacaoFaturaRepository = importacaoFaturaRepository;
        _transacaoCartaoRepository = transacaoCartaoRepository;
    }

    /// <param name="despesasNovas">As despesas criadas no mesmo processo, que o banco ainda não tem.</param>
    public async Task<ConciliacaoEstornos> ConciliarAsync(IdUsuario idUsuario, IReadOnlyCollection<Despesa> despesasNovas, CancellationToken ct)
    {
        IReadOnlyList<ImportacaoFatura> importacoes = await _importacaoFaturaRepository.ListarAsync(ct);

        List<TransacaoCartao> transacoesFaturas = [];
        foreach (MesReferencia mes in importacoes.ListarMesesVencimento())
            transacoesFaturas.AddRange(await _transacaoCartaoRepository.ListarFaturaEmAsync(mes, ct));

        // Todas, e não só as que o banco tem como cobradas: a cobrança feita antes, no mesmo processo, ainda está só em memória.
        IReadOnlyList<DespesaAdiada> adiadas = await _despesaRepository.ListarAdiadasAsync(ct);
        IReadOnlyList<DespesaParcelada> parceladas = await _despesaRepository.ListarParceladasAsync(ct);
        Despesa[] despesas = adiadas
            .Concat<Despesa>(parceladas)
            .Concat(despesasNovas)
            .ToArray();

        return ConciliacaoEstornosService.Conciliar(idUsuario, transacoesFaturas, despesas);
    }

    /// <summary>
    /// Registra na despesa recém-vinculada o estorno que a fatura já trouxe. Só a compra do cartão tem estorno: a saída da conta
    /// não muda nada.
    /// </summary>
    /// <param name="transacao">A transação que acabou de ser vinculada, com o vínculo ainda só em memória.</param>
    /// <param name="despesasNovas">A despesa vinculada, quando o vínculo a criou e o banco ainda não a tem; senão, vazia.</param>
    public async Task ConciliarAposVinculoAsync(Transacao transacao, IReadOnlyCollection<Despesa> despesasNovas, CancellationToken ct)
    {
        if (transacao is TransacaoCartao)
            await ConciliarAsync(transacao.IdUsuario, despesasNovas, ct);
    }
}
