namespace ControleFinanceiro.WebApi.Endpoints.Cartoes.AlterarCicloFatura;

public sealed record class AlterarCicloFaturaCartaoRequest
{
    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdCartao { get; init; }

    public int DiaVencimento { get; init; }
    public int DiaFechamento { get; init; }
}
