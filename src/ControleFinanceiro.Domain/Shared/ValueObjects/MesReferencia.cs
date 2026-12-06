namespace ControleFinanceiro.Domain.Shared.ValueObjects;

public sealed class MesReferencia : ComparableValueObject
{
    public int Mes { get; }
    public int Ano { get; }
    public DateOnly Inicio { get; }
    public DateOnly Fim { get; }

    private MesReferencia(int mes, int ano)
    {
        Mes = mes;
        Ano = ano;
        Inicio = new DateOnly(ano, mes, 1);
        Fim = new DateOnly(ano, mes, DateTime.DaysInMonth(ano, mes));
    }

    public static Result<MesReferencia> Criar(int mes, int ano)
    {
        if (mes is < 1 or > 12)
            return Result.Failure<MesReferencia>($"Mês deve estar entre 1 e 12. Valor fornecido: {mes}");

        if (ano is < 1 or > 9999)
            return Result.Failure<MesReferencia>($"Ano deve estar entre 1 e 9999. Valor fornecido: {ano}");

        return new MesReferencia(mes, ano);
    }

    /// <exception cref="InvalidOperationException">Quando o mês de referência é 01/1, o primeiro que o <see cref="DateOnly"/> representa.</exception>
    public MesReferencia Anterior()
    {
        if (Inicio == DateOnly.MinValue)
            throw new InvalidOperationException($"Não há mês de referência anterior a '{this}'");

        return Inicio.AddMonths(-1);
    }

    /// <summary>O mês <paramref name="meses"/> meses antes deste.</summary>
    /// <param name="meses">Zero ou mais.</param>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="meses"/> é negativo.</exception>
    /// <exception cref="InvalidOperationException">
    /// Quando o mês passa de 01/1, o primeiro que o <see cref="DateOnly"/> representa, como no <see cref="Anterior()"/>.
    /// </exception>
    public MesReferencia Anterior(int meses)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(meses);

        int mesesRestantes = (Ano - DateOnly.MinValue.Year) * 12 + (Mes - DateOnly.MinValue.Month);
        if (meses > mesesRestantes)
            throw new InvalidOperationException($"Não há mês de referência {meses} meses antes de '{this}'");

        return Inicio.AddMonths(-meses);
    }

    /// <exception cref="InvalidOperationException">Quando o mês de referência é 12/9999, o último que o <see cref="DateOnly"/> representa.</exception>
    public MesReferencia Posterior()
    {
        if (Fim == DateOnly.MaxValue)
            throw new InvalidOperationException($"Não há mês de referência posterior a '{this}'");

        return Inicio.AddMonths(1);
    }

    /// <summary>O mês <paramref name="meses"/> meses depois deste.</summary>
    /// <param name="meses">Zero ou mais.</param>
    /// <exception cref="ArgumentOutOfRangeException">Quando <paramref name="meses"/> é negativo.</exception>
    /// <exception cref="InvalidOperationException">
    /// Quando o mês passa de 12/9999, o último que o <see cref="DateOnly"/> representa, como no <see cref="Posterior()"/>.
    /// </exception>
    public MesReferencia Posterior(int meses)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(meses);

        int mesesRestantes = (DateOnly.MaxValue.Year - Ano) * 12 + (DateOnly.MaxValue.Month - Mes);
        if (meses > mesesRestantes)
            throw new InvalidOperationException($"Não há mês de referência {meses} meses depois de '{this}'");

        return Inicio.AddMonths(meses);
    }

    /// <summary>
    /// Tenta criar um <see cref="DateOnly"/> representando o dia específico dentro do mês de referência. 
    /// Caso o dia seja inválido para o mês de referência atual, retorna uma falha.
    /// </summary>
    /// <param name="dia">O componente dia da data</param>
    public Result<DateOnly> NoDia(int dia)
    {
        return Result.Try(
            () => new DateOnly(Ano, Mes, dia),
            _ => $"O dia {dia} é inválido para o mês de referência atual '{this}'");
    }

    /// <summary>
    /// Cria um <see cref="DateOnly"/> representando o dia específico dentro do mês de referência.
    /// </summary>
    /// <param name="dia">O componente dia da data, que existe em todo mês</param>
    public DateOnly NoDia(DiaValidoEmTodoMes dia) => new(Ano, Mes, dia);

    /// <summary>Os meses que o <paramref name="periodo"/> toca, do mês do início ao do fim, em ordem.</summary>
    public static IReadOnlyList<MesReferencia> Entre(Periodo periodo)
    {
        MesReferencia ultimo = periodo.Fim;
        List<MesReferencia> meses = [periodo.Inicio];

        while (meses[^1] < ultimo)
            meses.Add(meses[^1].Posterior());

        return meses;
    }

    /// <summary>Os dias do mês, do primeiro ao último.</summary>
    public Periodo Periodo => Periodo.Criar(Inicio, Fim).Value;

    public bool Contem(DateOnly data) => Periodo.Contem(data);
    public bool Contem(DateTimeOffset data) => Contem(data.ToDateOnly());

    public override string ToString() => $"{Mes:00}/{Ano}";

    public static bool operator >(MesReferencia a, MesReferencia b) => a.Inicio > b.Inicio;
    public static bool operator <(MesReferencia a, MesReferencia b) => a.Inicio < b.Inicio;
    public static bool operator >=(MesReferencia a, MesReferencia b) => a.Inicio >= b.Inicio;
    public static bool operator <=(MesReferencia a, MesReferencia b) => a.Inicio <= b.Inicio;

    protected override IEnumerable<IComparable> GetComparableEqualityComponents()
    {
        yield return Inicio;
    }

    public static explicit operator MesReferencia((int Mes, int Ano) referencia) => Criar(referencia.Mes, referencia.Ano).Value;

    public static implicit operator MesReferencia(DateTimeOffset referencia) => new(referencia.Month, referencia.Year);
    public static implicit operator MesReferencia(DateOnly referencia) => new(referencia.Month, referencia.Year);
}
