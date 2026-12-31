namespace ControleFinanceiro.WebApi.Endpoints.Transferencias.Desfazer;

public sealed record class DesfazerTransferenciaPropriaRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdTransferenciaPropria { get; init; }
}
