using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// Uma despesa vista num mês, com a situação dela: a <see cref="DespesaMesGravada"/> ou a <see cref="DespesaMesProjetada"/>.
/// Ela não tem id próprio: o que a identifica é o id da <see cref="Despesa"/>, o mesmo antes e depois de gravada.
/// </summary>
public abstract record class DespesaMes
{
    public abstract Despesa Despesa { get; }

    /// <summary>
    /// O pagamento da despesa no mês, já pago quando o pagamento da fatura a cobre
    /// (<see cref="Services.PagamentoDespesaMesService"/>). A própria despesa pode ainda o ter como pendente.
    /// </summary>
    public Pagamento Pagamento { get; }

    /// <summary>
    /// O valor que vale para o <see cref="Pagamento"/>: o efetivo quando pago, o cobrado quando a fatura cobrou a despesa,
    /// senão o projetado.
    /// </summary>
    public ReaisNaoNegativo ValorVigente => Pagamento.EstaPago
        ? Pagamento.ValorEfetivo
        : Despesa.ValorVigenteDoMes(Pagamento.MesReferencia).Value;

    public SituacaoDespesaMes Situacao { get; }

    /// <summary>
    /// Verdadeiro quando a despesa está <see cref="SituacaoDespesaMes.AConferir"/> e alguma compra da fatura pode ser a dela.
    /// Na projetada, o usuário confirma a ligação da compra. Na já gravada, a confirmação é recusada, porque daria duas despesas da
    /// recorrente no mês: a compra continua avulsa, e as duas contam no balanço.
    /// </summary>
    public bool PossuiCompraCandidata { get; }

    /// <summary>Verdadeiro quando a despesa conta no balanço do mês.</summary>
    public abstract bool EntraNoBalanco { get; }

    private protected DespesaMes(Pagamento pagamento, SituacaoDespesaMes situacao, bool possuiCompraCandidata)
    {
        Pagamento = pagamento;
        Situacao = situacao;
        PossuiCompraCandidata = possuiCompraCandidata;
    }
}

/// <summary>A despesa que já está gravada.</summary>
public sealed record class DespesaMesGravada : DespesaMes
{
    public override Despesa Despesa { get; }

    public override bool EntraNoBalanco => true;

    private DespesaMesGravada(Despesa despesa, Pagamento pagamento, SituacaoDespesaMes situacao, bool possuiCompraCandidata)
        : base(pagamento, situacao, possuiCompraCandidata)
    {
        Despesa = despesa;
    }

    internal static DespesaMesGravada Registrada(Despesa despesa, Pagamento pagamento) =>
        new(despesa, pagamento, SituacaoDespesaMes.Registrada, possuiCompraCandidata: false);

    internal static DespesaMesGravada AConferir(DespesaAdiada despesa, Pagamento pagamento, bool possuiCompraCandidata) =>
        new(despesa, pagamento, SituacaoDespesaMes.AConferir, possuiCompraCandidata);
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

    private DespesaMesProjetada(DespesaInteira despesa, Pagamento pagamento, SituacaoDespesaMes situacao, bool possuiCompraCandidata)
        : base(pagamento, situacao, possuiCompraCandidata)
    {
        Despesa = despesa;
    }

    internal static DespesaMesProjetada Prevista(DespesaInteira despesa, Pagamento pagamento) =>
        new(despesa, pagamento, SituacaoDespesaMes.Prevista, possuiCompraCandidata: false);

    internal static DespesaMesProjetada AConferir(DespesaAdiada despesa, Pagamento pagamento, bool possuiCompraCandidata) =>
        new(despesa, pagamento, SituacaoDespesaMes.AConferir, possuiCompraCandidata);
}
