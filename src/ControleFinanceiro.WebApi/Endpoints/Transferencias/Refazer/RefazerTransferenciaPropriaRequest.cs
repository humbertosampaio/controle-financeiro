namespace ControleFinanceiro.WebApi.Endpoints.Transferencias.Refazer;

public sealed record class RefazerTransferenciaPropriaRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdTransferenciaPropria { get; init; }
}
