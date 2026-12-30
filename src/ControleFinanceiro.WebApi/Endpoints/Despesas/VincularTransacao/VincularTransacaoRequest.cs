namespace ControleFinanceiro.WebApi.Endpoints.Despesas.VincularTransacao;

public sealed record class VincularTransacaoRequest
{
    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdUsuario { get; init; }

    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdDespesa { get; init; }

    public Guid IdTransacao { get; init; }

    /// <summary>O mês em que a listagem trouxe a despesa: ela é procurada só entre as desse mês.</summary>
    public MesDespesaDto MesDespesa { get; init; } = new();
}
