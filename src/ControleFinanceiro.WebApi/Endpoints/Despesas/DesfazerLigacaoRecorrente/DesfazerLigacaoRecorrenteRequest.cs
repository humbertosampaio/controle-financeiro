namespace ControleFinanceiro.WebApi.Endpoints.Despesas.DesfazerLigacaoRecorrente;

/// <summary>Todos os campos vêm da rota.</summary>
public sealed record class DesfazerLigacaoRecorrenteRequest
{
    public Guid IdUsuario { get; init; }

    public Guid IdDespesa { get; init; }
}
