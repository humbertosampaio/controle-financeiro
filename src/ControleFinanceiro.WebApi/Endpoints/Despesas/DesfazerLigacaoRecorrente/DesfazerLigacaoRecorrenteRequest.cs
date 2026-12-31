namespace ControleFinanceiro.WebApi.Endpoints.Despesas.DesfazerLigacaoRecorrente;

public sealed record class DesfazerLigacaoRecorrenteRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdDespesa { get; init; }
}
