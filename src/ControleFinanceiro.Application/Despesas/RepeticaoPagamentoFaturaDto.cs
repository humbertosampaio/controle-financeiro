namespace ControleFinanceiro.Application.Despesas;

/// <summary>O relato da repetição do pagamento das faturas, só com contagens.</summary>
/// <param name="DespesasPagas">As despesas que a saída de cada fatura pagou nesta repetição.</param>
public sealed record RepeticaoPagamentoFaturaDto(int DespesasPagas);
