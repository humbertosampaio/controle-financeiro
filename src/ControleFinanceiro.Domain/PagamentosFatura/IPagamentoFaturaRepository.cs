namespace ControleFinanceiro.Domain.PagamentosFatura;

/// <summary>Enxerga só os pagamentos de fatura do usuário atual.</summary>
public interface IPagamentoFaturaRepository
{
    /// <summary>Todos os pagamentos de fatura do usuário atual, na coleção que confere as regras entre eles.</summary>
    Task<PagamentosFaturas> ListarAsync(CancellationToken cancellationToken);

    Task AdicionarAsync(IEnumerable<PagamentoFatura> pagamentos, CancellationToken cancellationToken);

    /// <summary>Apaga o pagamento, com os cartões que ele cobre.</summary>
    void Remover(PagamentoFatura pagamento);
}
