namespace ControleFinanceiro.WebApi.Endpoints.Empresas.DesfazerDevolucaoAporte;

public sealed record class DesfazerDevolucaoAporteRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdTransacao { get; init; }
}
