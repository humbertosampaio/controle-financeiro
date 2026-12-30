namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// Uma despesa vista num mês, com a situação dela: a <see cref="DespesaMesGravada"/> ou a <see cref="DespesaMesProjetada"/>.
/// Ela não tem id próprio: o que a identifica é o id da <see cref="Despesa"/>, o mesmo antes e depois de gravada.
/// </summary>
public abstract record class DespesaMes
{
    public abstract Despesa Despesa { get; }
    public SituacaoDespesaMes Situacao { get; }

    /// <summary>
    /// Verdadeiro quando a despesa está <see cref="SituacaoDespesaMes.AConferir"/> e alguma compra da fatura pode ser a dela.
    /// </summary>
    public bool PossuiCompraCandidata { get; }

    /// <summary>Verdadeiro quando a despesa conta no balanço do mês.</summary>
    public abstract bool EntraNoBalanco { get; }

    private protected DespesaMes(SituacaoDespesaMes situacao, bool possuiCompraCandidata)
    {
        Situacao = situacao;
        PossuiCompraCandidata = possuiCompraCandidata;
    }
}

/// <summary>A despesa que já está gravada.</summary>
public sealed record class DespesaMesGravada : DespesaMes
{
    public override Despesa Despesa { get; }

    public override bool EntraNoBalanco => true;

    private DespesaMesGravada(Despesa despesa, SituacaoDespesaMes situacao, bool possuiCompraCandidata)
        : base(situacao, possuiCompraCandidata)
    {
        Despesa = despesa;
    }

    internal static DespesaMesGravada Registrada(Despesa despesa) =>
        new(despesa, SituacaoDespesaMes.Registrada, possuiCompraCandidata: false);

    internal static DespesaMesGravada AConferir(DespesaAdiada despesa, bool possuiCompraCandidata) =>
        new(despesa, SituacaoDespesaMes.AConferir, possuiCompraCandidata);
}

/// <summary>A despesa que a recorrente prevê para o mês e que ainda não está gravada.</summary>
public sealed record class DespesaMesProjetada : DespesaMes
{
    public override DespesaInteira Despesa { get; }

    /// <summary>
    /// Só a <see cref="SituacaoDespesaMes.Prevista"/>: a compra da que está a conferir pode já contar como despesa avulsa, e o
    /// valor dobraria.
    /// </summary>
    public override bool EntraNoBalanco => Situacao == SituacaoDespesaMes.Prevista;

    private DespesaMesProjetada(DespesaInteira despesa, SituacaoDespesaMes situacao, bool possuiCompraCandidata)
        : base(situacao, possuiCompraCandidata)
    {
        Despesa = despesa;
    }

    internal static DespesaMesProjetada Prevista(DespesaInteira despesa) =>
        new(despesa, SituacaoDespesaMes.Prevista, possuiCompraCandidata: false);

    internal static DespesaMesProjetada AConferir(DespesaAdiada despesa, bool possuiCompraCandidata) =>
        new(despesa, SituacaoDespesaMes.AConferir, possuiCompraCandidata);
}
