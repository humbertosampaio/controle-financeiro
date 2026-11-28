using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Application.Abstractions;

/// <summary>Entrega o evento a cada <see cref="IEventHandler{TEvent}"/> do tipo dele.</summary>
public interface IEventDispatcher
{
    Task DispatchAsync(IDomainEvent evento, CancellationToken ct);
}
