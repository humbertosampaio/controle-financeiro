using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using static ControleFinanceiro.Domain.Despesas.FormaPagamento;

namespace ControleFinanceiro.Domain.Despesas;

public sealed class DespesaSimples : DespesaInteira
{
    private DespesaSimples()
    {
    }

    private DespesaSimples(
        IdDespesa id,
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        IdCategoriaDespesa? idCategoria,
        DateOnly dataOcorrencia,
        FormaPagamento formaPagamento,
        IdDespesaRecorrente? idDespesaRecorrente,
        Pagamento pagamento)
        : base(
            id,
            idUsuario,
            idBeneficiario,
            descricao,
            idCategoria,
            dataOcorrencia,
            formaPagamento,
            idDespesaRecorrente,
            pagamento)
    {
    }

    /// <summary>A despesa já paga, no dia em que ocorreu.</summary>
    public static Result<DespesaSimples> Criar(
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        IdCategoriaDespesa? idCategoria,
        DateOnly dataOcorrencia,
        FormaPagamento formaPagamento,
        ReaisNaoNegativo valor)
    {
        if (formaPagamento == Credito)
            return Result.Failure<DespesaSimples>($"{Credito} não é uma forma de pagamento válida para despesa simples");

        Pagamento pagamento = Pagamento.Pago(valor, dataOcorrencia, dataOcorrencia);
        return new DespesaSimples(
            IdDespesa.FromNewVersion7Guid(),
            idUsuario,
            idBeneficiario,
            descricao,
            idCategoria,
            dataOcorrencia,
            formaPagamento,
            idDespesaRecorrente: null,
            pagamento);
    }

    /// <summary>
    /// A despesa do mês que uma recorrente prevê, ainda pendente, com o pagamento projetado para o dia em que ela
    /// ocorre.
    /// </summary>
    public static Result<DespesaSimples> Prever(
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        IdCategoriaDespesa? idCategoria,
        DateOnly dataOcorrencia,
        FormaPagamento formaPagamento,
        ReaisNaoNegativo valor,
        IdDespesaRecorrente idDespesaRecorrente)
    {
        if (formaPagamento == Credito)
            return Result.Failure<DespesaSimples>($"{Credito} não é uma forma de pagamento válida para despesa simples");

        Pagamento pagamento = Pagamento.Pendente(valor, dataProjetada: dataOcorrencia);
        return new DespesaSimples(
            IdDespesa.DaRecorrente(idDespesaRecorrente, pagamento.MesReferencia),
            idUsuario,
            idBeneficiario,
            descricao,
            idCategoria,
            dataOcorrencia,
            formaPagamento,
            idDespesaRecorrente,
            pagamento);
    }

    /// <summary>
    /// Interno porque só o <see cref="Services.VinculoTransacaoService"/> confere a transação. A despesa que nasceu paga,
    /// sem transação, aceita ser paga pela saída.
    /// </summary>
    internal Result<VinculoTransacao, Erro> PagarCom(
        IdTransacao idTransacao,
        DateOnly dataEfetiva,
        ReaisNaoNegativo valorEfetivo,
        bool refazerVinculoDesfeito)
    {
        return Vincular(idTransacao, refazerVinculoDesfeito, () => PagarComCore(idTransacao, dataEfetiva, valorEfetivo));
    }

    private UnitResult<Erro> PagarComCore(IdTransacao idTransacao, DateOnly dataEfetiva, ReaisNaoNegativo valorEfetivo)
    {
        if (Pagamento.FoiPagoPorTransacao)
            return ErroDespesaJaPaga.Instancia;

        Pagamento = Pagamento.PagarCom(idTransacao, dataEfetiva, valorEfetivo);
        return UnitResult.Success<Erro>();
    }

    /// <summary>Volta o pagamento a pendente.</summary>
    protected override UnitResult<Erro> DesfazerVinculoCore(IdTransacao idTransacao) => Pagamento.Reabrir(idTransacao).Map(p => Pagamento = p);

    /// <summary>Sempre nada: a simples não é cobrada, e a saída a paga direto.</summary>
    public override Maybe<Pagamento> PagamentoCobradoPor(IdTransacao idTransacao) => Maybe<Pagamento>.None;

    public override Maybe<Pagamento> PagamentoRealizadoPor(IdTransacao idTransacao) =>
        Pagamento.IdTransacao == idTransacao ? Pagamento : Maybe<Pagamento>.None;

    /// <summary>Sempre falso: a simples não é cobrada.</summary>
    protected override bool FoiCobradaEm(MesReferencia mesReferencia) => false;

    /// <summary>A saída que pagou a simples.</summary>
    protected override Maybe<IdTransacao> TransacaoVinculada =>
        Pagamento.IdTransacao is IdTransacao idTransacao ? idTransacao : Maybe<IdTransacao>.None;
}
