namespace ControleFinanceiro.WebApi.Endpoints.Empresas.DesfazerDevolucaoAporte;

/// <summary>Todos os campos vêm da rota.</summary>
public sealed record class DesfazerDevolucaoAporteRequest
{
    public Guid IdUsuario { get; init; }

    public Guid IdTransacao { get; init; }
}
