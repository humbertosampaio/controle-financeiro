namespace ControleFinanceiro.Application.Despesas;

/// <summary>O relato da repetição do pagamento das faturas, só com contagens.</summary>
/// <param name="DespesasPagas">As despesas que a saída de cada fatura pagou nesta repetição.</param>
/// <param name="FaturasPagasPorVariasSaidas">
/// As faturas que mais de uma saída pagou: nenhuma é repetida, e o usuário decide qual saída paga o que chegou depois.
/// </param>
public sealed record RepeticaoPagamentoFaturaDto(int DespesasPagas, int FaturasPagasPorVariasSaidas);
