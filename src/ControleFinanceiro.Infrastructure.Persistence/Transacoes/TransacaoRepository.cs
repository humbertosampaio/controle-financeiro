using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;

namespace ControleFinanceiro.Infrastructure.Persistence.Transacoes;

internal sealed class TransacaoRepository : ITransacaoRepository
{
    private readonly DbSet<Transacao> _dbSet;
    private readonly DbSet<Beneficiario> _beneficiarios;

    public TransacaoRepository(ControleFinanceiroDbContext dbContext)
    {
        _dbSet = dbContext.Transacoes;
        _beneficiarios = dbContext.Beneficiarios;
    }

    public async Task<Maybe<Transacao>> ObterAsync(IdTransacao idTransacao, CancellationToken cancellationToken) =>
        await _dbSet.FindAsync([idTransacao], cancellationToken);

    /// <remarks>
    /// Em duas consultas, porque o LINQ não compara a coluna convertida do alias da transação com o alias owned do
    /// beneficiário: a primeira lê os aliases do usuário, e a segunda os compara já convertidos.
    /// </remarks>
    public async Task<IReadOnlyList<Transacao>> ListarSaidasSemBeneficiarioAsync(CancellationToken cancellationToken)
    {
        List<string> textosAlias = await _beneficiarios
            .SelectMany(b => b.Aliases)
            .Select(a => a.Alias.TextoNormalizado)
            .ToListAsync(cancellationToken);
        Alias[] aliases = textosAlias.Select(texto => (Alias)texto).ToArray();

        return await _dbSet
            .Where(t => t.AliasTextoBeneficiario != null && !aliases.Contains(t.AliasTextoBeneficiario))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Transacao>> ListarDoMesAsync(MesReferencia mesReferencia, CancellationToken cancellationToken)
    {
        return await _dbSet
            .Where(t => t.Data >= mesReferencia.Inicio && t.Data <= mesReferencia.Fim)
            .OrderBy(t => t.Data)
            .ThenBy(t => t.Id)
            .ToListAsync(cancellationToken);
    }
}
