namespace ControleFinanceiro.WebApi.Endpoints.Usuarios.ListarPendenciasCartao;

public sealed record class ListarPendenciasCartaoRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdUsuario { get; init; }
}
