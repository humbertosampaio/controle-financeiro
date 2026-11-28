using ControleFinanceiro.Application.Abstractions;
using Microsoft.EntityFrameworkCore.Storage;

namespace ControleFinanceiro.Infrastructure.Persistence;

internal sealed class EntityFrameworkTransaction : IUnitOfWorkTransaction
{
    private readonly ControleFinanceiroDbContext _controleFinanceiroDbContext;
    private readonly IDbContextTransaction _transacao;

    public EntityFrameworkTransaction(ControleFinanceiroDbContext dbContext, IDbContextTransaction transacao)
    {
        _controleFinanceiroDbContext = dbContext;
        _transacao = transacao;
    }

    public Task CommitAsync(CancellationToken cancellationToken) =>
        _transacao.CommitAsync(cancellationToken);

    public async Task RollbackAsync(CancellationToken cancellationToken)
    {
        await _transacao.RollbackAsync(cancellationToken);
        _controleFinanceiroDbContext.ChangeTracker.Clear();
    }

    public ValueTask DisposeAsync() =>
        _transacao.DisposeAsync();
}
