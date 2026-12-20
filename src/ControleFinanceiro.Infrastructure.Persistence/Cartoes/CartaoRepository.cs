using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Cartoes;
using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;

namespace ControleFinanceiro.Infrastructure.Persistence.Cartoes;

internal sealed class CartaoRepository : ICartaoRepository
{
    private readonly DbSet<Cartao> _dbSet;
    private readonly IUsuarioAtual _usuarioAtual;

    public CartaoRepository(ControleFinanceiroDbContext dbContext, IUsuarioAtual usuarioAtual)
    {
        _dbSet = dbContext.Cartoes;
        _usuarioAtual = usuarioAtual;
    }

    /// <remarks>O filtro do <see cref="ControleFinanceiroDbContext"/> já deixa só os cartões do usuário atual.</remarks>
    public async Task<CartoesUsuario> ListarAsync(CancellationToken cancellationToken) =>
        new(_usuarioAtual.Id, await _dbSet.ToListAsync(cancellationToken));

    public async Task<Maybe<Cartao>> ObterAsync(IdCartao idCartao, CancellationToken cancellationToken) =>
        await _dbSet.FindAsync([idCartao], cancellationToken);

    public async Task AdicionarAsync(Cartao cartao, CancellationToken cancellationToken) =>
        await _dbSet.AddAsync(cartao, cancellationToken);
}
