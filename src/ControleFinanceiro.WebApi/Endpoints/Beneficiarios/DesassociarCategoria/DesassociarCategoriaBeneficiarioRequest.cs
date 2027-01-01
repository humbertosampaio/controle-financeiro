namespace ControleFinanceiro.WebApi.Endpoints.Beneficiarios.DesassociarCategoria;

public sealed record class DesassociarCategoriaBeneficiarioRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdBeneficiario { get; init; }
}
