namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// A geração das despesas de um mês: o que foi feito de cada recorrente vigente no mês. Cada uma está num grupo só.
/// </summary>
/// <param name="Geradas">As despesas criadas, uma por recorrente, que quem chama grava.</param>
/// <param name="Ligadas">As despesas que a fatura importada já tinha trazido e que foram ligadas à recorrente delas.</param>
/// <param name="AConfirmar">
/// As recorrentes sem despesa que têm alguma compra candidata na fatura importada, mas com dúvida: mais de uma serve, uma serve
/// também a outra recorrente ou o valor passa da margem.
/// </param>
/// <param name="SemCompra">As recorrentes sem despesa que não têm compra candidata na fatura importada.</param>
/// <param name="JaComDespesa">As recorrentes que já tinham despesa no mês e ficaram de fora da geração.</param>
public sealed record class GeracaoDespesasDoMes(
    IReadOnlyList<Despesa> Geradas,
    IReadOnlyList<DespesaAdiada> Ligadas,
    IReadOnlyList<DespesaRecorrente> AConfirmar,
    IReadOnlyList<DespesaRecorrente> SemCompra,
    IReadOnlyList<DespesaRecorrente> JaComDespesa);
