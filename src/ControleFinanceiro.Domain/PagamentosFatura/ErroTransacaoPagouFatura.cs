using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.PagamentosFatura;

/// <summary>
/// A saída já pagou uma fatura, no pagamento <see cref="IdPagamentoFatura"/>, e por isso não paga uma despesa nem entra
/// numa transferência própria.
/// </summary>
public sealed class ErroTransacaoPagouFatura : Erro
{
    public IdPagamentoFatura IdPagamentoFatura { get; }

    internal ErroTransacaoPagouFatura(IdPagamentoFatura idPagamentoFatura)
        : base("PagamentosFatura.TransacaoPagouFatura", "A transação já pagou uma fatura; desfaça o pagamento da fatura antes.")
    {
        IdPagamentoFatura = idPagamentoFatura;
    }
}
