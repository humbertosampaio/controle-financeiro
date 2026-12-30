namespace ControleFinanceiro.Application.Abstractions;

/// <summary>Os eventos gravados que o worker ainda não tratou, de todos os usuários e de todos os tipos.</summary>
public interface IEventosPendentes
{
    Task<EventosPendentesDto> ContarAsync(CancellationToken cancellationToken);
}
