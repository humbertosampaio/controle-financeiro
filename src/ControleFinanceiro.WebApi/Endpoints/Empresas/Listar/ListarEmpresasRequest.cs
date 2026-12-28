namespace ControleFinanceiro.WebApi.Endpoints.Empresas.Listar;

public sealed record class ListarEmpresasRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdUsuario { get; init; }
}
