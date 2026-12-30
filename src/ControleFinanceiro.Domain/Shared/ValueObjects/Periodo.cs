namespace ControleFinanceiro.Domain.Shared.ValueObjects;

/// <summary>
/// Um intervalo de dias, com o início e o fim inclusos, como os dias que uma importação cobre ou os de um mês. No
/// extrato, é o período pedido à fonte.
/// </summary>
public sealed class Periodo : ValueObject
{
    private const string ErroInicioDepoisFim = "O início do período não pode ser depois do fim.";

    public DateOnly Inicio { get; }
    public DateOnly Fim { get; }

    private Periodo(DateOnly inicio, DateOnly fim)
    {
        Inicio = inicio;
        Fim = fim;
    }

    /// <summary>O período, ou a falha quando o início é depois do fim.</summary>
    public static Result<Periodo> Criar(DateOnly inicio, DateOnly fim)
    {
        if (inicio > fim)
            return Result.Failure<Periodo>(ErroInicioDepoisFim);

        return new Periodo(inicio, fim);
    }

    /// <summary>O dia antes do início; o próprio início quando ele já é a menor data que existe.</summary>
    public DateOnly VesperaInicio => Inicio == DateOnly.MinValue ? Inicio : Inicio.AddDays(-1);

    public bool Contem(DateOnly data) => data >= Inicio && data <= Fim;

    /// <summary>O mesmo período, começando <paramref name="diasAntes"/> dias antes e terminando <paramref name="diasDepois"/> dias depois.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Quando algum dos dias é negativo: é bug de quem chama.</exception>
    public Periodo Ampliado(int diasAntes, int diasDepois)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(diasAntes);
        ArgumentOutOfRangeException.ThrowIfNegative(diasDepois);

        return new Periodo(Inicio.AddDays(-diasAntes), Fim.AddDays(diasDepois));
    }

    /// <summary>O menor período que contém os dois, do início mais cedo ao fim mais tarde.</summary>
    public Periodo Unir(Periodo outro) =>
        new(Inicio < outro.Inicio ? Inicio : outro.Inicio, Fim > outro.Fim ? Fim : outro.Fim);

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Inicio;
        yield return Fim;
    }
}
