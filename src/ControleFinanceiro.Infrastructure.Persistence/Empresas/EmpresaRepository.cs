using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Empresas;
using Microsoft.EntityFrameworkCore;

namespace ControleFinanceiro.Infrastructure.Persistence.Empresas;

internal sealed class EmpresaRepository : IEmpresaRepository
{
    private readonly DbSet<Empresa> _dbSet;
    private readonly IUsuarioAtual _usuarioAtual;

    public EmpresaRepository(ControleFinanceiroDbContext dbContext, IUsuarioAtual usuarioAtual)
    {
        _dbSet = dbContext.Empresas;
        _usuarioAtual = usuarioAtual;
    }

    /// <remarks>
    /// O filtro do <see cref="ControleFinanceiroDbContext"/> já deixa só as empresas do usuário atual, e o id v7 dá a ordem do
    /// cadastro.
    /// </remarks>
    public async Task<EmpresasUsuario> ListarAsync(CancellationToken cancellationToken)
    {
        List<Empresa> empresas = await _dbSet
            .OrderBy(e => e.Id)
            .ToListAsync(cancellationToken);

        return new(_usuarioAtual.Id, empresas);
    }

    public async Task AdicionarAsync(Empresa empresa, CancellationToken cancellationToken) =>
        await _dbSet.AddAsync(empresa, cancellationToken);
}
