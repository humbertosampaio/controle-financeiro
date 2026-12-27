namespace ControleFinanceiro.Domain.Transferencias;

/// <summary>Enxerga só as transferências entre contas próprias do usuário atual.</summary>
public interface ITransferenciaPropriaRepository
{
    /// <summary>
    /// Todas as transferências do usuário atual, vigentes e desfeitas, na coleção que confere as regras entre elas.
    /// </summary>
    Task<TransferenciasProprias> ListarAsync(CancellationToken cancellationToken);

    /// <summary>A transferência do id, vigente ou desfeita.</summary>
    Task<Maybe<TransferenciaPropria>> ObterAsync(IdTransferenciaPropria idTransferenciaPropria, CancellationToken cancellationToken);

    Task AdicionarAsync(IEnumerable<TransferenciaPropria> transferencias, CancellationToken cancellationToken);
}
