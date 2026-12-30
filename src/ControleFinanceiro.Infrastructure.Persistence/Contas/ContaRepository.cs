using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Contas;
using Microsoft.EntityFrameworkCore;

namespace ControleFinanceiro.Infrastructure.Persistence.Contas;

internal sealed class ContaRepository : IContaRepository
{
    private readonly DbSet<ContaBancaria> _dbSet;
    private readonly IUsuarioAtual _usuarioAtual;

    public ContaRepository(ControleFinanceiroDbContext dbContext, IUsuarioAtual usuarioAtual)
    {
        _dbSet = dbContext.Contas;
        _usuarioAtual = usuarioAtual;
    }

    /// <remarks>O filtro do <see cref="ControleFinanceiroDbContext"/> já deixa só as contas do usuário atual.</remarks>
    public async Task<ContasUsuario> ListarAsync(CancellationToken cancellationToken) =>
        new(_usuarioAtual.Id, await _dbSet.ToListAsync(cancellationToken));

    public async Task AdicionarAsync(ContaBancaria conta, CancellationToken cancellationToken) =>
        await _dbSet.AddAsync(conta, cancellationToken);
}
