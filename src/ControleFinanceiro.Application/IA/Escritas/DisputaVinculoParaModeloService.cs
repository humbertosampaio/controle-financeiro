using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Application.IA.Escritas;

/// <summary>
/// Carrega o que disputa o vínculo num mês, para a trava do vínculo automático conferir se o par é único. O que conta como
/// já vinculado é a <see cref="IVisaoConciliacao"/> que decide. Os repositórios enxergam só o usuário atual.
/// </summary>
public sealed class DisputaVinculoParaModeloService
{
    private readonly ITransacaoContaRepository _transacoesConta;
    private readonly ITransacaoCartaoRepository _transacoesCartao;
    private readonly IDespesaRepository _despesas;
    private readonly IVisaoConciliacao _visaoConciliacao;

    public DisputaVinculoParaModeloService(
        ITransacaoContaRepository transacoesConta,
        ITransacaoCartaoRepository transacoesCartao,
        IDespesaRepository despesas,
        IVisaoConciliacao visaoConciliacao)
    {
        _transacoesConta = transacoesConta;
        _transacoesCartao = transacoesCartao;
        _despesas = despesas;
        _visaoConciliacao = visaoConciliacao;
    }

    /// <param name="mesDespesa">
    /// O <see cref="Transacao.MesDespesa"/>: a compra do cartão entra no mês em que a fatura vence, e não no da data dela.
    /// </param>
    public async Task<DisputaVinculoMes> CarregarAsync(MesReferencia mesDespesa, CancellationToken cancellationToken)
    {
        IReadOnlyList<TransacaoConta> transacoesConta = await _transacoesConta.ListarDoMesAsync(mesDespesa, cancellationToken);
        IReadOnlyList<TransacaoCartao> transacoesCartao = await _transacoesCartao.ListarFaturaEmAsync(mesDespesa, cancellationToken);
        Transacao[] saidas = transacoesConta
            .Concat<Transacao>(transacoesCartao)
            .Where(transacao => transacao.EhSaida)
            .ToArray();

        IReadOnlyList<Despesa> despesasQueUsam = await _despesas.ListarQueUsamAsync(saidas, cancellationToken);
        IReadOnlyList<Despesa> despesasMes = await _despesas.ListarDoMesAsync(mesDespesa, cancellationToken);

        return new DisputaVinculoMes(
            saidas.Where(saida => _visaoConciliacao.TransacaoAguardaVinculo(saida, despesasQueUsam)).ToArray(),
            despesasMes.Where(despesa => _visaoConciliacao.DespesaAguardaVinculo(despesa, mesDespesa)).ToArray());
    }
}
