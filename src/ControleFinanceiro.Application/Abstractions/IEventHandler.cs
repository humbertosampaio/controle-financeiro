using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Application.Abstractions;

/// <summary>
/// Trata um evento de domínio depois do commit que o registrou, na transação do processamento da mensagem. É achado pela
/// DI pelo tipo do evento, e tratar o mesmo evento de novo não muda o resultado.
/// </summary>
public interface IEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent evento, CancellationToken ct);
}
