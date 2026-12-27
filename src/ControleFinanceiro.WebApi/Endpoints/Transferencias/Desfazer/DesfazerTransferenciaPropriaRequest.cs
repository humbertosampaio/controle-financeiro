namespace ControleFinanceiro.WebApi.Endpoints.Transferencias.Desfazer;

/// <summary>Todos os campos vêm da rota.</summary>
public sealed record class DesfazerTransferenciaPropriaRequest
{
    public Guid IdUsuario { get; init; }

    public Guid IdTransferenciaPropria { get; init; }
}
