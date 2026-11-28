namespace ControleFinanceiro.Application.Abstractions;

public interface IUnitOfWork
{
    Task<int> CommitAsync(CancellationToken cancellationToken);

    /// <summary>Abre uma transação que junta os <see cref="CommitAsync"/> seguintes num commit só.</summary>
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken);
}
