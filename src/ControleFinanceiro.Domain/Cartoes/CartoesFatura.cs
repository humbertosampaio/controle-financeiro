namespace ControleFinanceiro.Domain.Cartoes;

/// <summary>Os cartões que entram na importação de uma fatura, com o que guarda o pagamento da fatura anterior.</summary>
/// <param name="Cartoes">
/// Um cartão por final distinto dos lançamentos, na ordem em que os finais aparecem, e o <paramref name="Principal"/>
/// no fim quando ele não tem compra na fatura.
/// </param>
/// <param name="Principal">
/// O principal vigente do banco quando a fatura traz o pagamento da fatura anterior, que vai para a importação dele;
/// vazio quando ela não traz.
/// </param>
public sealed record class CartoesFatura(IReadOnlyList<Cartao> Cartoes, Maybe<Cartao> Principal)
{
    /// <summary>Se a importação do cartão guarda o pagamento da fatura anterior.</summary>
    public bool GuardaPagamentoAnterior(Cartao cartao) => Principal.HasValue && Principal.Value == cartao;
}
