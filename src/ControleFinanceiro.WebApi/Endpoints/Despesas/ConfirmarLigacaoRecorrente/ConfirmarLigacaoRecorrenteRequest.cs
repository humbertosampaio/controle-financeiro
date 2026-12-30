namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ConfirmarLigacaoRecorrente;

public sealed record class ConfirmarLigacaoRecorrenteRequest
{
    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdUsuario { get; init; }

    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdDespesa { get; init; }

    public Guid IdDespesaRecorrente { get; init; }
}
