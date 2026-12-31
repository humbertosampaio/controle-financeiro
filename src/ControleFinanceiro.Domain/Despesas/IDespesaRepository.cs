using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>Enxerga só as despesas do usuário atual.</summary>
public interface IDespesaRepository
{
    /// <summary>Só as gravadas com pagamento no mês, sem as que uma recorrente ainda projeta nele.</summary>
    Task<IReadOnlyList<Despesa>> ListarGravadasDoMesAsync(MesReferencia mesReferencia, CancellationToken cancellationToken);

    Task<IReadOnlyList<DespesaParcelada>> ListarParceladasAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<DespesaAdiada>> ListarAdiadasAsync(CancellationToken cancellationToken);

    /// <summary>As despesas da recorrente em todos os meses, nascidas dela ou ligadas a ela.</summary>
    Task<IReadOnlyList<DespesaInteira>> ListarDaRecorrenteAsync(IdDespesaRecorrente idDespesaRecorrente, CancellationToken cancellationToken);

    Task<Maybe<Despesa>> ObterAsync(IdDespesa idDespesa, CancellationToken cancellationToken);

    /// <summary>A despesa que a compra do cartão cobrou, a adiada ou a parcelada por uma das parcelas.</summary>
    Task<Maybe<Despesa>> ObterPelaCobrancaAsync(IdTransacao idTransacao, CancellationToken cancellationToken);

    /// <summary>A despesa simples que a transação pagou. As da fatura que ela pagou não entram: quem as tem é o pagamento da fatura.</summary>
    Task<Maybe<DespesaSimples>> ObterPeloPagamentoAsync(IdTransacao idTransacao, CancellationToken cancellationToken);

    /// <summary>As despesas simples que alguma das transações pagou, pela regra do <see cref="ObterPeloPagamentoAsync"/>.</summary>
    Task<IReadOnlyList<DespesaSimples>> ListarPagasPorAsync(IReadOnlyCollection<IdTransacao> idsTransacao, CancellationToken cancellationToken);

    /// <summary>As despesas que alguma das compras do cartão cobrou, a adiada ou a parcelada por uma das parcelas, cada uma uma vez.</summary>
    Task<IReadOnlyList<Despesa>> ListarCobradasPorAsync(IReadOnlyCollection<IdTransacao> idsTransacao, CancellationToken cancellationToken);

    Task AdicionarAsync(IEnumerable<Despesa> despesas, CancellationToken cancellationToken);
}
