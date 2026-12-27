using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Transferencias;
using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;

namespace ControleFinanceiro.Infrastructure.Persistence.Transferencias;

internal sealed class TransferenciaPropriaRepository : ITransferenciaPropriaRepository
{
    private readonly DbSet<TransferenciaPropria> _dbSet;
    private readonly IUsuarioAtual _usuarioAtual;

    public TransferenciaPropriaRepository(ControleFinanceiroDbContext dbContext, IUsuarioAtual usuarioAtual)
    {
        _dbSet = dbContext.TransferenciasProprias;
        _usuarioAtual = usuarioAtual;
    }

    /// <remarks>O filtro do <see cref="ControleFinanceiroDbContext"/> já deixa só as transferências do usuário atual.</remarks>
    public async Task<TransferenciasProprias> ListarAsync(CancellationToken cancellationToken) =>
        new(_usuarioAtual.Id, await _dbSet.ToListAsync(cancellationToken));

    public async Task<Maybe<TransferenciaPropria>> ObterAsync(IdTransferenciaPropria idTransferenciaPropria, CancellationToken cancellationToken) =>
        await _dbSet.FindAsync([idTransferenciaPropria], cancellationToken);

    public async Task AdicionarAsync(IEnumerable<TransferenciaPropria> transferencias, CancellationToken cancellationToken) =>
        await _dbSet.AddRangeAsync(transferencias, cancellationToken);
}
