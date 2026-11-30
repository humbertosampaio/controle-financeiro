using ControleFinanceiro.Domain.Sugestoes;

namespace ControleFinanceiro.Application.Conciliacao;

/// <summary>
/// Para onde vai cada sugestão que o agente aceitou. Recebe uma por vez, assim que é aceita.
/// </summary>
public interface IDestinoSugestoes
{
    Task EntregarAsync(SugestaoVinculo sugestao, CancellationToken cancellationToken);
}
