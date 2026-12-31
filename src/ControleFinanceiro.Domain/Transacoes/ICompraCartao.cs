using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Transacoes;

/// <summary>
/// Uma linha da fatura do cartão de onde nasce uma despesa do cartão: o <see cref="LancamentoCartao"/>, lido da fatura
/// na importação, ou a <see cref="TransacaoCartao"/>, já gravada, quando o alias do beneficiário chega depois.
/// </summary>
public interface ICompraCartao
{
    DateOnly Data { get; }
    TextoObrigatorio Descricao { get; }
    ReaisNaoNegativo ValorAbsoluto { get; }

    /// <summary>Nula na compra à vista.</summary>
    Parcela? Parcela { get; }

    Alias? AliasTextoBeneficiario { get; }
    Alias? AliasCategoriaBanco { get; }

    /// <summary>Verdadeiro na saída com parcela que menciona o beneficiário, de que a despesa precisa.</summary>
    bool GeraDespesaParcelada { get; }

    /// <returns>Vazio quando a compra não <see cref="GeraDespesaParcelada"/>.</returns>
    internal Maybe<CompraParceladaCartao> ComoParcelada()
    {
        return GeraDespesaParcelada && Parcela is Parcela parcela
            ? new CompraParceladaCartao(this, parcela)
            : Maybe<CompraParceladaCartao>.None;
    }
}
