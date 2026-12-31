using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.PagamentosFatura;

/// <summary>
/// A saída já pagou outra fatura: de outro mês de vencimento, ou sem nenhum cartão em comum com esta.
/// Uma saída paga uma fatura só.
/// </summary>
public sealed class ErroTransacaoPagouOutraFatura : Erro
{
    public static readonly ErroTransacaoPagouOutraFatura Instancia = new();

    internal ErroTransacaoPagouOutraFatura()
        : base("PagamentosFatura.TransacaoPagouOutraFatura", "A saída já pagou outra fatura; desfaça esse pagamento antes de trocar.")
    {
    }
}
