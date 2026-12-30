using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Shared;
using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;

namespace ControleFinanceiro.Infrastructure.Persistence.Outbox;

/// <summary>
/// Grava e lê as mensagens do outbox. Sem porta no domínio, porque a mensagem não é agregado: só a contagem das não
/// processadas sai da persistência, pela <see cref="IEventosPendentes"/>.
/// </summary>
public sealed class MensagemOutboxRepository : IEventosPendentes
{
    /// <summary>A chave que junta todas as mensagens num grupo, para as contagens saírem numa consulta só.</summary>
    private const int GrupoUnico = 1;

    private readonly DbSet<MensagemOutbox> _dbSet;
    private readonly TimeProvider _timeProvider;

    public MensagemOutboxRepository(ControleFinanceiroDbContext dbContext, TimeProvider timeProvider)
    {
        _dbSet = dbContext.MensagensOutbox;
        _timeProvider = timeProvider;
    }

    /// <summary>Uma mensagem pendente por evento, gravada no próximo <see cref="DbContext.SaveChangesAsync(CancellationToken)"/>.</summary>
    public void Adicionar(IEnumerable<IDomainEvent> eventos)
    {
        DateTimeOffset registradaEm = _timeProvider.GetUtcNow();
        MensagemOutbox[] mensagens = eventos
            .Select(evento => MensagemOutbox.Registrar(
                DomainEventSerializer.GetTypeName(evento),
                DomainEventSerializer.Serialize(evento),
                registradaEm))
            .ToArray();

        _dbSet.AddRange(mensagens);
    }

    /// <summary>
    /// A pendente que menos falhou e, entre elas, a mais antiga, abaixo do máximo de falhas, travada até o fim da transação
    /// aberta. A que outra transação já travou é pulada, para duas instâncias não tratarem a mesma mensagem. Sem LINQ por
    /// cima do SQL, que o EF embrulharia numa subconsulta com a trava dentro.
    /// </summary>
    public async Task<Maybe<MensagemOutbox>> ObterProximaPendenteAsync(int falhasMaximas, CancellationToken cancellationToken)
    {
        MensagemOutbox[] mensagens = await _dbSet
            .FromSql($"""
                SELECT id, tipo, conteudo, registrada_em, processada_em, falhas, ultimo_erro
                FROM mensagens_outbox
                WHERE processada_em IS NULL AND falhas < {falhasMaximas}
                ORDER BY falhas, registrada_em
                LIMIT 1
                FOR UPDATE SKIP LOCKED
                """)
            .ToArrayAsync(cancellationToken);

        return mensagens.SingleOrDefault();
    }

    /// <summary>
    /// As não processadas, separadas pelas que já falharam. Numa consulta só: em duas, a mensagem que falhasse entre elas
    /// sumiria das duas contagens, e a fila pareceria vazia.
    /// </summary>
    public async Task<EventosPendentesDto> ContarAsync(CancellationToken cancellationToken)
    {
        EventosPendentesDto? contagem = await _dbSet
            .Where(mensagem => mensagem.ProcessadaEm == null)
            .GroupBy(_ => GrupoUnico)
            .Select(naoProcessadas => new EventosPendentesDto(
                naoProcessadas.Count(mensagem => mensagem.Falhas == 0),
                naoProcessadas.Count(mensagem => mensagem.Falhas > 0)))
            .SingleOrDefaultAsync(cancellationToken);

        return contagem ?? EventosPendentesDto.Nenhum;
    }

    /// <summary>Soma uma falha e grava o erro, direto no banco, fora da transação do processamento que falhou.</summary>
    public async Task RegistrarFalhaAsync(Guid idMensagem, string erro, CancellationToken cancellationToken)
    {
        string ultimoErro = erro.Length > MensagemOutbox.TamanhoMaximoUltimoErro ? erro[..MensagemOutbox.TamanhoMaximoUltimoErro] : erro;

        await _dbSet
            .Where(mensagem => mensagem.Id == idMensagem)
            .ExecuteUpdateAsync(
                propriedades => propriedades
                    .SetProperty(mensagem => mensagem.Falhas, mensagem => mensagem.Falhas + 1)
                    .SetProperty(mensagem => mensagem.UltimoErro, ultimoErro),
                cancellationToken);
    }
}
