using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Categorias;
using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;

namespace ControleFinanceiro.Infrastructure.Persistence.Categorias;

internal sealed class CategoriaDespesaRepository : ICategoriaDespesaRepository
{
    private readonly DbSet<CategoriaDespesa> _dbSet;
    private readonly IUsuarioAtual _usuarioAtual;

    public CategoriaDespesaRepository(ControleFinanceiroDbContext dbContext, IUsuarioAtual usuarioAtual)
    {
        _dbSet = dbContext.Categorias;
        _usuarioAtual = usuarioAtual;
    }

    /// <remarks>O filtro do <see cref="ControleFinanceiroDbContext"/> já deixa só as categorias do usuário atual.</remarks>
    public async Task<CategoriasUsuario> ListarAsync(CancellationToken cancellationToken) =>
        new(_usuarioAtual.Id, await _dbSet.ToListAsync(cancellationToken));

    public async Task<Maybe<CategoriaDespesa>> ObterAsync(IdCategoriaDespesa idCategoria, CancellationToken cancellationToken) =>
        await _dbSet.FindAsync([idCategoria], cancellationToken);

    public async Task AdicionarAsync(CategoriaDespesa categoria, CancellationToken cancellationToken) =>
        await _dbSet.AddAsync(categoria, cancellationToken);

    public async Task AdicionarTodasAsync(IEnumerable<CategoriaDespesa> categorias, CancellationToken cancellationToken) =>
        await _dbSet.AddRangeAsync(categorias, cancellationToken);
}
