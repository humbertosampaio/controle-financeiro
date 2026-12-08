using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;

namespace ControleFinanceiro.Infrastructure.Persistence.Transacoes;

internal sealed class TransacaoRepository : ITransacaoRepository
{
    private readonly DbSet<Transacao> _dbSet;

    public TransacaoRepository(ControleFinanceiroDbContext dbContext)
    {
        _dbSet = dbContext.Transacoes;
    }

    public async Task<Maybe<Transacao>> ObterAsync(IdTransacao idTransacao, CancellationToken cancellationToken) =>
        await _dbSet.FindAsync([idTransacao], cancellationToken);

    /// <remarks>
    /// Por SQL, porque o alias da transação é uma coluna convertida e o do beneficiário, um owned: o LINQ não os compara. O
    /// filtro do usuário vale por fora, e o do alias é do mesmo usuário da transação.
    /// </remarks>
    public async Task<IReadOnlyList<Transacao>> ListarSaidasSemBeneficiarioAsync(CancellationToken cancellationToken)
    {
        return await _dbSet
            .FromSql($"""
                SELECT
                    t.id, t.tipo, t.id_usuario, t.id_importacao, t.data, t.hora, t.valor, t.descricao, t.contraparte,
                    t.categoria_banco, t.alias_texto_beneficiario, t.chave_deduplicacao, t.id_conta, t.id_cartao,
                    t.mes_vencimento_fatura, t.parcela_numero, t.parcela_total, t.eh_pagamento_fatura_anterior
                FROM transacoes t
                WHERE t.alias_texto_beneficiario IS NOT NULL
                AND NOT EXISTS (
                    SELECT 1 FROM aliases_beneficiarios a
                    WHERE a.id_usuario = t.id_usuario AND a.texto_normalizado = t.alias_texto_beneficiario)
                """)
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
