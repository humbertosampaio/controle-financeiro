namespace ControleFinanceiro.WebApi.Endpoints.Beneficiarios.ListarPendencias;

public sealed record class ListarPendenciasBeneficiarioRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdUsuario { get; init; }
}
