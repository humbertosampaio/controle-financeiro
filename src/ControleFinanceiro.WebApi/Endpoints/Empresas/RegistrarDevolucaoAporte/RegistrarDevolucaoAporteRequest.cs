namespace ControleFinanceiro.WebApi.Endpoints.Empresas.RegistrarDevolucaoAporte;

public sealed record class RegistrarDevolucaoAporteRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdTransacao { get; init; }
}
