using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Despesas;

[ValueObject]
public readonly partial struct IdParcelaDespesa
{
    private static Validation Validate(Guid input) => Id.Validar(input);
}

public sealed class ParcelaDespesa : Entity<IdParcelaDespesa>, IComparable<ParcelaDespesa>
{
    public int NumeroParcela { get; private set; }
    public Pagamento Pagamento { get; private set; } = null!;

    /// <summary>A compra da fatura que cobrou a parcela, ou nulo enquanto nenhuma a cobrou.</summary>
    public Cobranca? Cobranca { get; private set; }

    /// <summary>O mês do pagamento. Não é mapeada: numa consulta do EF, use <c>Pagamento.MesReferencia</c>.</summary>
    public MesReferencia MesReferencia => Pagamento.MesReferencia;

    /// <summary>Verdadeiro quando uma compra da fatura cobrou a parcela.</summary>
    public bool TemCobranca => Cobranca is not null;

    /// <summary>
    /// Verdadeiro quando a parcela está pendente e nenhuma compra da fatura a cobrou: o vencimento dela ainda é o
    /// projetado pelo ciclo do cartão.
    /// </summary>
    public bool AguardaCobranca => !TemCobranca && Pagamento.EstaPendente;

    public ReaisPositivo ValorProjetado => Pagamento.ValorProjetado;

    /// <summary>O efetivo quando paga, o cobrado quando a fatura a cobrou, senão o projetado.</summary>
    public ReaisPositivo ValorVigente => Pagamento.ValorVigenteCom(Cobranca);

    private ParcelaDespesa()
    {
    }

    private ParcelaDespesa(
        IdParcelaDespesa id,
        int numeroParcela,
        Pagamento pagamento)
            : base(id)
    {
        NumeroParcela = numeroParcela;
        Pagamento = pagamento;
    }

    /// <summary>
    /// Compara pelo número, a ordem das parcelas numa compra, e desempata pelo id, para só a própria parcela empatar.
    /// </summary>
    public int CompareTo(ParcelaDespesa? other)
    {
        if (other is null)
            return 1;

        int porNumero = NumeroParcela.CompareTo(other.NumeroParcela);
        return porNumero != 0 ? porNumero : Id.CompareTo(other.Id);
    }

    /// <summary>A mesma ordem quando a comparação vem pela base, que sozinha compararia pelo id.</summary>
    public override int CompareTo(Entity<IdParcelaDespesa>? other) =>
        other is ParcelaDespesa parcela ? CompareTo(parcela) : base.CompareTo(other);

    internal static ParcelaDespesa CriarPendente(int numeroParcela, VencimentoFatura vencimento, ReaisPositivo valor)
    {
        Pagamento pagamento = Pagamento.Pendente(valor, vencimento);
        return new ParcelaDespesa(IdParcelaDespesa.FromNewVersion7Guid(), numeroParcela, pagamento);
    }

    /// <summary>A parcela já paga, com o vencimento projetado como data efetiva, a única data que se conhece dela.</summary>
    internal static ParcelaDespesa CriarPaga(int numeroParcela, VencimentoFatura vencimento, ReaisPositivo valor)
    {
        DateOnly data = vencimento;
        return new ParcelaDespesa(IdParcelaDespesa.FromNewVersion7Guid(), numeroParcela, Pagamento.Pago(valor, data, data));
    }

    /// <summary>Cobrar não paga: o pagamento continua como está, e a parcela que nasceu paga continua paga.</summary>
    internal UnitResult<Erro> CobrarCom(Cobranca cobranca)
    {
        if (TemCobranca)
            return ErroDespesaJaCobrada.Instancia;

        Cobranca = cobranca;
        return UnitResult.Success<Erro>();
    }

    /// <summary>
    /// Paga a parcela pela saída que pagou a fatura, com a data dela e o valor cobrado, quando ela tem cobrança e está
    /// pendente. Devolve se pagou: a parcela que nasceu paga ou ainda não foi cobrada fica como está.
    /// </summary>
    internal bool PagarFatura(IdTransacao idTransacao, DateOnly dataPagamento)
    {
        Maybe<Pagamento> pago = Pagamento.PagarPelaFatura(Cobranca, idTransacao, dataPagamento);
        if (pago.HasNoValue)
            return false;

        Pagamento = pago.Value;
        return true;
    }

    /// <summary>
    /// Passa a parcela que <see cref="AguardaCobranca"/> a vencer no <paramref name="vencimento"/>, no mesmo mês. Devolve
    /// se mudou: a parcela cobrada, a paga e a que já vence nessa data ficam como estão.
    /// </summary>
    /// <param name="vencimento">O vencimento projetado no mês da parcela.</param>
    internal bool ReprojetarVencimento(VencimentoFatura vencimento)
    {
        if (!AguardaCobranca || (VencimentoFatura)Pagamento.DataProjetada == vencimento)
            return false;

        Pagamento = Pagamento.ReprojetarPara(vencimento);
        return true;
    }

    /// <summary>Devolve a parcela a pendente, com a cobrança preservada.</summary>
    /// <remarks>Chamado só para as parcelas pagas pela transação, que a <see cref="DespesaParcelada"/> já escolheu.</remarks>
    internal void DesfazerPagamento() => Pagamento = Pagamento.Reabrir();

    /// <summary>
    /// Tira a cobrança. A parcela paga por uma transação, a da fatura, falha com <see cref="ErroDespesaJaPaga"/>; a que
    /// nasceu paga, sem transação, perde a cobrança e continua paga.
    /// </summary>
    internal UnitResult<Erro> DesfazerCobranca()
    {
        if (Pagamento.IdTransacao is not null)
            return ErroDespesaJaPaga.Instancia;

        Cobranca = null;
        return UnitResult.Success<Erro>();
    }
}
