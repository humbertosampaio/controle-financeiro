namespace ControleFinanceiro.WebApi.Endpoints.Despesas.DesfazerVinculo;

/// <summary>Todos os campos vêm da rota.</summary>
public sealed record class DesfazerVinculoRequest
{
    public Guid IdDespesa { get; init; }

    public Guid IdTransacao { get; init; }
}
