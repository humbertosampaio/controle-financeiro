namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ListarComprasCandidatas;

public sealed record class ListarComprasCandidatasRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdUsuario { get; init; }

    /// <summary>Vem da rota.</summary>
    public Guid IdDespesaRecorrente { get; init; }
}
