namespace ControleFinanceiro.WebApi.Endpoints.Despesas.DesfazerPagamentoFatura;

public sealed record class DesfazerPagamentoFaturaRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdTransacao { get; init; }
}
