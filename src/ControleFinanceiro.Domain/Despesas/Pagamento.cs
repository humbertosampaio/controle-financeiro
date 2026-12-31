using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using System.Diagnostics.CodeAnalysis;

namespace ControleFinanceiro.Domain.Despesas;

public sealed class Pagamento : ValueObject
{
    public ReaisNaoNegativo ValorProjetado { get; }
    public StatusPagamento Status { get; }
    /// <summary>O mês da data projetada, guardado à parte para o banco filtrar e indexar por ele.</summary>
    public MesReferencia MesReferencia { get; }
    public DateOnly DataProjetada { get; }
    public DateOnly? DataEfetiva { get; }
    public ReaisNaoNegativo? ValorEfetivo { get; }

    /// <summary>
    /// A transação que pagou: a saída na simples, a saída que pagou a fatura na despesa do cartão. Nulo quando o
    /// pagamento não está pago ou nasceu pago, sem transação.
    /// </summary>
    public IdTransacao? IdTransacao { get; }

    /// <summary>
    /// Verdadeiro quando uma transação importada pagou: a saída na simples, a saída que pagou a fatura na despesa do
    /// cartão. O pagamento que nasceu pago, como a parcela anterior à primeira fatura importada, não foi.
    /// </summary>
    public bool FoiPagoPorTransacao => IdTransacao is not null;

    [MemberNotNullWhen(true, nameof(DataEfetiva), nameof(ValorEfetivo))]
    public bool EstaPago => Status == StatusPagamento.Pago;

    /// <summary>Verdadeiro quando o pagamento ainda vai acontecer: nem pago, nem estornado, nem cancelado.</summary>
    public bool EstaPendente => Status == StatusPagamento.Pendente;

    /// <summary>Verdadeiro quando a fatura cobrou e um estorno devolveu a cobrança: não há o que pagar.</summary>
    public bool FoiEstornado => Status == StatusPagamento.Estornado;

    /// <summary>Verdadeiro quando o pagamento não deve acontecer, porque uma parcela anterior da compra foi estornada.</summary>
    public bool FoiCancelado => Status == StatusPagamento.Cancelado;

    /// <summary>
    /// O valor que vale para o pagamento: o efetivo quando pago, o cobrado quando a fatura cobrou a despesa, senão o
    /// projetado. No estornado, é o valor cobrado e devolvido, e no cancelado, o que seria pago: nenhum dos dois é gasto.
    /// </summary>
    /// <param name="cobranca">A cobrança da despesa do cartão, ou nulo quando não há.</param>
    public ReaisNaoNegativo ValorVigenteCom(Cobranca? cobranca) => EstaPago ? ValorEfetivo : cobranca?.Valor ?? ValorProjetado;

    private Pagamento(
        ReaisNaoNegativo valorProjetado,
        StatusPagamento status,
        MesReferencia mesReferencia,
        DateOnly dataProjetada,
        DateOnly? dataEfetiva,
        ReaisNaoNegativo? valorEfetivo,
        IdTransacao? idTransacao)
    {
        ValorProjetado = valorProjetado;
        Status = status;
        MesReferencia = mesReferencia;
        DataProjetada = dataProjetada;
        DataEfetiva = dataEfetiva;
        ValorEfetivo = valorEfetivo;
        IdTransacao = idTransacao;
    }

    /// <summary>O construtor de quando o pagamento é lido sem a transação, que a parcela não guarda.</summary>
    private Pagamento(
        ReaisNaoNegativo valorProjetado,
        StatusPagamento status,
        MesReferencia mesReferencia,
        DateOnly dataProjetada,
        DateOnly? dataEfetiva,
        ReaisNaoNegativo? valorEfetivo)
        : this(valorProjetado, status, mesReferencia, dataProjetada, dataEfetiva, valorEfetivo, idTransacao: null)
    {
    }

    public static Pagamento Pendente(ReaisNaoNegativo valorProjetado, DateOnly dataProjetada) =>
        new(valorProjetado, StatusPagamento.Pendente, mesReferencia: dataProjetada, dataProjetada, dataEfetiva: null, valorEfetivo: null, idTransacao: null);

    /// <summary>O pagamento já pago sem transação conhecida, com o valor projetado como efetivo.</summary>
    public static Pagamento Pago(ReaisNaoNegativo valorProjetado, DateOnly dataProjetada, DateOnly dataEfetiva) =>
        new(valorProjetado, StatusPagamento.Pago, mesReferencia: dataProjetada, dataProjetada, dataEfetiva, valorEfetivo: valorProjetado, idTransacao: null);

    /// <summary>O mesmo pagamento, agora pago pela transação. O valor, o mês e a data projetados não mudam.</summary>
    public Pagamento PagarCom(IdTransacao idTransacao, DateOnly dataEfetiva, ReaisNaoNegativo valorEfetivo) =>
        new(ValorProjetado, StatusPagamento.Pago, MesReferencia, DataProjetada, dataEfetiva, valorEfetivo, idTransacao);

    /// <summary>
    /// O mesmo pagamento, agora pago pela saída que pagou a fatura, com a data dela e o valor cobrado como efetivo. Nada
    /// quando não há cobrança ou o pagamento não está pendente: só se paga pela fatura o que ela cobrou e ninguém devolveu.
    /// </summary>
    /// <param name="cobranca">A cobrança da despesa do cartão, ou nulo quando não há.</param>
    public Maybe<Pagamento> PagarPelaFatura(Cobranca? cobranca, IdTransacao idTransacao, DateOnly dataPagamento)
    {
        if (cobranca is null || !EstaPendente)
            return Maybe<Pagamento>.None;

        return PagarCom(idTransacao, dataPagamento, cobranca.Valor);
    }

    /// <summary>O mesmo pagamento, agora estornado. O que estava pago perde os dados efetivos.</summary>
    public Pagamento Estornar() => RemoverDadosEfetivos(StatusPagamento.Estornado);

    /// <summary>O mesmo pagamento, agora cancelado, sem dados efetivos.</summary>
    public Pagamento Cancelar() => RemoverDadosEfetivos(StatusPagamento.Cancelado);

    private Pagamento RemoverDadosEfetivos(StatusPagamento novoStatus) =>
        new(ValorProjetado, novoStatus, MesReferencia, DataProjetada, dataEfetiva: null, valorEfetivo: null, idTransacao: null);

    /// <summary>O mesmo pagamento de volta a pendente, sem os dados efetivos: o pago, o estornado ou o cancelado.</summary>
    public Pagamento Reabrir() => Pendente(ValorProjetado, DataProjetada);

    /// <summary>O mesmo pagamento pendente, com outra data projetada no mesmo mês. O valor e o mês não mudam.</summary>
    /// <exception cref="InvalidOperationException">Quando o pagamento não está pendente: a data dele não vai mais mudar.</exception>
    /// <exception cref="ArgumentException">Quando a data é de outro mês.</exception>
    public Pagamento ReprojetarPara(DateOnly dataProjetada)
    {
        if (!EstaPendente)
            throw new InvalidOperationException("O pagamento não está pendente.");

        if ((MesReferencia)dataProjetada != MesReferencia)
            throw new ArgumentException("A data é de outro mês.", nameof(dataProjetada));

        return Pendente(ValorProjetado, dataProjetada);
    }

    /// <summary>
    /// O mesmo pagamento de volta a pendente, quando a transação o pagou. Falha com
    /// <see cref="ErroTransacaoNaoPagouADespesa"/> quando ele não está pago, nasceu pago ou foi pago por outra transação.
    /// </summary>
    public Result<Pagamento, Erro> Reabrir(IdTransacao idTransacao)
    {
        if (IdTransacao != idTransacao)
            return ErroTransacaoNaoPagouADespesa.Instancia;

        return Reabrir();
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return ValorProjetado;
        yield return Status;
        yield return MesReferencia;
        yield return DataProjetada;
        yield return DataEfetiva;
        yield return ValorEfetivo;
        yield return IdTransacao;
    }
}
