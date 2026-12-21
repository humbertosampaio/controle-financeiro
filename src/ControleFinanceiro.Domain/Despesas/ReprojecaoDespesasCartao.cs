namespace ControleFinanceiro.Domain.Despesas;

/// <summary>O que uma reprojeção das despesas do cartão no ciclo dele fez.</summary>
/// <param name="Parceladas">Quantas despesas parceladas tiveram alguma parcela reprojetada.</param>
/// <param name="Adiadas">Quantas despesas adiadas de uma recorrente foram reprojetadas.</param>
public sealed record class ReprojecaoDespesasCartao(int Parceladas, int Adiadas)
{
    /// <summary>A reprojeção que não mudou nenhuma despesa.</summary>
    public static ReprojecaoDespesasCartao Nenhuma { get; } = new(Parceladas: 0, Adiadas: 0);
}
