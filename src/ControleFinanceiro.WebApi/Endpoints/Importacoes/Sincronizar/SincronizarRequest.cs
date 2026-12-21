namespace ControleFinanceiro.WebApi.Endpoints.Importacoes.Sincronizar;

public sealed record class SincronizarRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdUsuario { get; init; }
}
