namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ConciliarEstornos;

public sealed record class ConciliarEstornosRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdUsuario { get; init; }
}
