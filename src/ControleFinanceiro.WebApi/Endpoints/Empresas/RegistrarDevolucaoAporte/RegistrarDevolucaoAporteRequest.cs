namespace ControleFinanceiro.WebApi.Endpoints.Empresas.RegistrarDevolucaoAporte;

/// <summary>Todos os campos vêm da rota.</summary>
public sealed record class RegistrarDevolucaoAporteRequest
{
    public Guid IdUsuario { get; init; }

    public Guid IdTransacao { get; init; }
}
