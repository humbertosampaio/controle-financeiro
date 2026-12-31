using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Transacoes;

/// <summary>
/// Uma linha da fatura de um cartão: a compra, à vista ou parcelada, o estorno ou a tarifa. O pagamento da fatura anterior
/// não é linha: é o <see cref="Importacoes.PagamentoFaturaAnterior"/>.
/// </summary>
public sealed class LancamentoCartao : Lancamento, ICompraCartao
{
    /// <summary>Preenchida quando a fonte traz a parcela; nula na compra à vista.</summary>
    public Parcela? Parcela { get; }

    /// <summary>Verdadeiro quando o lançamento não traz parcela: a compra à vista, ou a entrada.</summary>
    public bool EhAVista => Parcela is null;

    /// <summary>
    /// O primeiro mês em que este lançamento pode vencer: o mês da <see cref="Lancamento.Data"/>, avançado um mês por
    /// parcela anterior a ele. A parcela traz a data da compra original, e cada parcela anterior venceu numa fatura antes
    /// desta; o lançamento à vista não avança.
    /// </summary>
    public MesReferencia PrimeiroMesVencimentoPossivel => Data.AddMonths(Parcela?.QuantidadeParcelasAnteriores ?? 0);

    private LancamentoCartao(
        DateOnly data,
        TimeOnly? hora,
        Reais valor,
        TextoObrigatorio descricao,
        TextoObrigatorio? textoContraparte,
        Parcela? parcela,
        string? categoriaBanco,
        IdentidadeLancamento identidade)
            : base(data, hora, valor, descricao, Contraparte.DoTexto(textoContraparte), categoriaBanco, identidade)
    {
        Parcela = parcela;
    }

    /// <param name="textoContraparte">Só o texto: a fatura não informa a titularidade.</param>
    public static LancamentoCartao Criar(
        DateOnly data,
        TimeOnly? hora,
        Reais valor,
        TextoObrigatorio descricao,
        TextoObrigatorio? textoContraparte,
        Parcela? parcela,
        string? categoriaBanco,
        IdentidadeLancamento identidade)
    {
        return new LancamentoCartao(data, hora, valor, descricao, textoContraparte, parcela, categoriaBanco, identidade);
    }

    /// <summary>
    /// A descrição, o estabelecimento, na saída. Nulo na entrada, como o estorno.
    /// </summary>
    public override string? TextoBeneficiario => TextoBeneficiarioDe(EhSaida, Descricao);

    /// <summary>A regra do <see cref="TextoBeneficiario"/>, também para a transação, que não guarda o lançamento.</summary>
    internal static string? TextoBeneficiarioDe(bool ehSaida, TextoObrigatorio descricao) => ehSaida ? descricao : null;

    /// <inheritdoc/>
    public bool GeraDespesaParcelada => EhSaida && Parcela is not null && MencionaBeneficiario;

    protected override IEnumerable<object?> ComponentesIgualdadeOrigem()
    {
        yield return Parcela;
    }
}
