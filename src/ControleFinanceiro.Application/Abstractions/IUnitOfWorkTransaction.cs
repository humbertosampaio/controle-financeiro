namespace ControleFinanceiro.Application.Abstractions;

/// <summary>
/// Uma transação aberta pelo <see cref="IUnitOfWork.BeginTransactionAsync"/>: os <see cref="IUnitOfWork.CommitAsync"/>
/// feitos enquanto ela está aberta só valem no <see cref="CommitAsync"/> dela. Descartada sem commit, é desfeita.
/// </summary>
public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);

    /// <summary>Desfaz a transação e esquece as alterações rastreadas, para o escopo seguir sem o que foi desfeito.</summary>
    Task RollbackAsync(CancellationToken cancellationToken);
}
