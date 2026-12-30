using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Beneficiarios;
using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;

namespace ControleFinanceiro.Infrastructure.Persistence.Beneficiarios;

internal sealed class BeneficiarioRepository : IBeneficiarioRepository
{
    private readonly DbSet<Beneficiario> _dbSet;
    private readonly IUsuarioAtual _usuarioAtual;

    public BeneficiarioRepository(ControleFinanceiroDbContext dbContext, IUsuarioAtual usuarioAtual)
    {
        _dbSet = dbContext.Beneficiarios;
        _usuarioAtual = usuarioAtual;
    }

    /// <remarks>O filtro do <see cref="ControleFinanceiroDbContext"/> já deixa só os beneficiários do usuário atual.</remarks>
    public async Task<BeneficiariosUsuario> ListarAsync(CancellationToken cancellationToken) =>
        new(_usuarioAtual.Id, await _dbSet.ToListAsync(cancellationToken));

    public async Task<Maybe<Beneficiario>> ObterAsync(IdBeneficiario idBeneficiario, CancellationToken cancellationToken) =>
        await _dbSet.FindAsync([idBeneficiario], cancellationToken);

    public async Task AdicionarAsync(Beneficiario beneficiario, CancellationToken cancellationToken) =>
        await _dbSet.AddAsync(beneficiario, cancellationToken);

    public async Task AdicionarTodosAsync(IEnumerable<Beneficiario> beneficiarios, CancellationToken cancellationToken) =>
        await _dbSet.AddRangeAsync(beneficiarios, cancellationToken);
}
