using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.PagamentosFatura;
using Microsoft.EntityFrameworkCore;

namespace ControleFinanceiro.Infrastructure.Persistence.PagamentosFatura;

internal sealed class PagamentoFaturaRepository : IPagamentoFaturaRepository
{
    private readonly DbSet<PagamentoFatura> _dbSet;
    private readonly IUsuarioAtual _usuarioAtual;

    public PagamentoFaturaRepository(ControleFinanceiroDbContext dbContext, IUsuarioAtual usuarioAtual)
    {
        _dbSet = dbContext.PagamentosFaturas;
        _usuarioAtual = usuarioAtual;
    }

    /// <remarks>O filtro do <see cref="ControleFinanceiroDbContext"/> já deixa só os pagamentos do usuário atual.</remarks>
    public async Task<PagamentosFaturas> ListarAsync(CancellationToken cancellationToken) =>
        new(_usuarioAtual.Id, await _dbSet.ToListAsync(cancellationToken));

    public async Task AdicionarAsync(IEnumerable<PagamentoFatura> pagamentos, CancellationToken cancellationToken) =>
        await _dbSet.AddRangeAsync(pagamentos, cancellationToken);

    public void Remover(PagamentoFatura pagamento) => _dbSet.Remove(pagamento);
}
