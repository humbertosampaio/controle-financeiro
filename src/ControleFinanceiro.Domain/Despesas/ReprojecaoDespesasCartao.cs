namespace ControleFinanceiro.Domain.Despesas;

/// <summary>O que uma reprojeção das despesas do cartão no ciclo dele fez.</summary>
/// <param name="Parceladas">As despesas parceladas que tiveram alguma parcela reprojetada.</param>
/// <param name="Adiadas">As despesas adiadas de uma recorrente que foram reprojetadas.</param>
public sealed record class ReprojecaoDespesasCartao(IReadOnlyList<DespesaParcelada> Parceladas, IReadOnlyList<DespesaAdiada> Adiadas)
{
    /// <summary>A reprojeção que não mudou nenhuma despesa.</summary>
    public static ReprojecaoDespesasCartao Nenhuma { get; } = new(Parceladas: [], Adiadas: []);
}
