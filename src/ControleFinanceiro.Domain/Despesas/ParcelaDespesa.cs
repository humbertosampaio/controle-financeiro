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

    /// <summary>Verdadeiro quando a fatura cobrou a parcela e um estorno a devolveu.</summary>
    public bool FoiEstornada => Pagamento.FoiEstornado;

    /// <summary>Verdadeiro quando a parcela não deveria mais ser cobrada, porque uma anterior foi estornada.</summary>
    public bool FoiCancelada => Pagamento.FoiCancelado;

    public ReaisNaoNegativo ValorProjetado => Pagamento.ValorProjetado;

    /// <summary>O efetivo quando paga, o cobrado quando a fatura a cobrou, senão o projetado.</summary>
    public ReaisNaoNegativo ValorVigente => Pagamento.ValorVigenteCom(Cobranca);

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

    internal static ParcelaDespesa CriarPendente(int numeroParcela, VencimentoFatura vencimento, ReaisNaoNegativo valor)
    {
        Pagamento pagamento = Pagamento.Pendente(valor, vencimento);
        return new ParcelaDespesa(IdParcelaDespesa.FromNewVersion7Guid(), numeroParcela, pagamento);
    }

    /// <summary>A parcela já paga, com o vencimento projetado como data efetiva, a única data que se conhece dela.</summary>
    internal static ParcelaDespesa CriarPaga(int numeroParcela, VencimentoFatura vencimento, ReaisNaoNegativo valor)
    {
        DateOnly data = vencimento;
        return new ParcelaDespesa(IdParcelaDespesa.FromNewVersion7Guid(), numeroParcela, Pagamento.Pago(valor, data, data));
    }

    /// <summary>
    /// Cobrar não paga: o pagamento continua como está, e a parcela que nasceu paga continua paga. Só a cancelada volta a
    /// pendente, porque o banco a cobrou de fato.
    /// </summary>
    internal UnitResult<Erro> CobrarCom(Cobranca cobranca)
    {
        if (TemCobranca)
            return ErroDespesaJaCobrada.Instancia;

        if (FoiCancelada)
            Pagamento = Pagamento.Reabrir();

        Cobranca = cobranca;
        return UnitResult.Success<Erro>();
    }

    /// <summary>
    /// Como fica o pagamento da parcela quando a saída paga a fatura, com a data dela e o valor cobrado. Vazio quando a
    /// parcela não tem cobrança ou não está pendente. A parcela não muda.
    /// </summary>
    internal Maybe<Pagamento> ObterPagamentoPelaFatura(IdTransacao idSaida, DateOnly dataPagamento) =>
        Pagamento.PagarPelaFatura(Cobranca, idSaida, dataPagamento);

    /// <summary>
    /// Paga a parcela pela saída que pagou a fatura, com a data dela e o valor cobrado, quando ela tem cobrança e está
    /// pendente. Devolve se pagou: a parcela que nasceu paga ou ainda não foi cobrada fica como está.
    /// </summary>
    internal bool PagarFatura(IdTransacao idTransacao, DateOnly dataPagamento)
    {
        Maybe<Pagamento> pago = ObterPagamentoPelaFatura(idTransacao, dataPagamento);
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
    /// Estorna a cobrança da parcela, pendente ou já paga. A já estornada falha com <see cref="ErroCobrancaJaEstornada"/>.
    /// </summary>
    /// <remarks>Chamado só para a parcela cobrada, que a <see cref="DespesaParcelada"/> já escolheu.</remarks>
    internal UnitResult<Erro> Estornar(IdTransacao idEstorno)
    {
        return Cobranca!.Estornar(idEstorno)
            .Tap(estornada => Cobranca = estornada)
            .Tap(() => Pagamento = Pagamento.Estornar());
    }

    /// <summary>
    /// Cancela a parcela sem cobrança quando uma anterior foi estornada, e a reabre quando nenhuma foi. A cobrada e a que
    /// nasceu paga ficam como estão.
    /// </summary>
    internal void AjustarCancelamento(bool temAnteriorEstornada)
    {
        if (TemCobranca || Pagamento.EstaPago)
            return;

        Pagamento = temAnteriorEstornada ? Pagamento.Cancelar() : Pagamento.Reabrir();
    }

    /// <summary>
    /// Tira a cobrança, e com ela o estorno: a estornada volta a pendente. A parcela paga por uma transação, a da fatura,
    /// falha com <see cref="ErroDespesaJaPaga"/>; a que nasceu paga, sem transação, perde a cobrança e continua paga.
    /// </summary>
    internal UnitResult<Erro> DesfazerCobranca()
    {
        if (Pagamento.FoiPagoPorTransacao)
            return ErroDespesaJaPaga.Instancia;

        if (FoiEstornada)
            Pagamento = Pagamento.Reabrir();

        Cobranca = null;
        return UnitResult.Success<Erro>();
    }
}
