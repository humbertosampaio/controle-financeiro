using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Application.Importacoes;

/// <summary>
/// Confere, pelo <see cref="ConferenciaTotalFaturaService"/>, se o que está gravado das faturas lidas da fonte soma o total
/// que o banco cobrou em cada uma. Só lê.
/// </summary>
public sealed class ConferenciaTotalFaturaAppService
{
    private readonly ICartaoRepository _cartaoRepository;
    private readonly IImportacaoFaturaRepository _importacaoFaturaRepository;
    private readonly ITransacaoCartaoRepository _transacaoCartaoRepository;

    public ConferenciaTotalFaturaAppService(
        ICartaoRepository cartaoRepository,
        IImportacaoFaturaRepository importacaoFaturaRepository,
        ITransacaoCartaoRepository transacaoCartaoRepository)
    {
        _cartaoRepository = cartaoRepository;
        _importacaoFaturaRepository = importacaoFaturaRepository;
        _transacaoCartaoRepository = transacaoCartaoRepository;
    }

    /// <param name="faturas">As faturas lidas da fonte, depois de gravadas as novas.</param>
    /// <returns>As diferenças das faturas que não fecham, na ordem das faturas recebidas.</returns>
    public async Task<IReadOnlyList<DiferencaTotalFatura>> ConferirAsync(
        IdUsuario idUsuario,
        IReadOnlyCollection<FaturaOpenFinance> faturas,
        CancellationToken ct)
    {
        CartoesUsuario cartoes = await _cartaoRepository.ListarAsync(ct);
        IReadOnlyList<ImportacaoFatura> importacoesFatura = await _importacaoFaturaRepository.ListarAsync(ct);

        List<TransacaoCartao> transacoesFaturas = [];
        foreach (MesReferencia mes in faturas.Select(f => f.Vencimento.Mes).Distinct())
            transacoesFaturas.AddRange(await _transacaoCartaoRepository.ListarFaturaEmAsync(mes, ct));

        return ConferenciaTotalFaturaService.Conferir(idUsuario, faturas, cartoes, importacoesFatura, transacoesFaturas);
    }
}
