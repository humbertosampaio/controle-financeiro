using ControleFinanceiro.Application.Abstractions;

namespace ControleFinanceiro.Infrastructure.Persistence;

/// <summary>
/// O <see cref="IUnitOfWork"/> com a <see cref="Application.Conciliacao.ModoAvaliacao"/> ligada: o servidor MCP nesse modo
/// muda agregados em memória, e qualquer gravação é bug e falha, em vez de levar essas mudanças ao banco.
/// </summary>
internal sealed class UnitOfWorkSomenteLeitura : IUnitOfWork
{
    private const string Mensagem = "O host está só de leitura: nada pode ser gravado.";

    public Task<int> CommitAsync(CancellationToken cancellationToken) => throw new InvalidOperationException(Mensagem);

    public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken) =>
        throw new InvalidOperationException(Mensagem);
}
