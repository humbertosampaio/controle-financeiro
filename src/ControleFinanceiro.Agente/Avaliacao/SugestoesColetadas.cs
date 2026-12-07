using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Domain.Sugestoes;

namespace ControleFinanceiro.Agente.Avaliacao;

/// <summary>
/// O destino das sugestões de uma avaliação: guarda em memória, para a comparação com o gabarito. Criado a cada avaliação
/// e nunca registrado no DI, para nenhum estado passar de uma avaliação a outra.
/// </summary>
public sealed class SugestoesColetadas : IDestinoSugestoes
{
    private readonly List<SugestaoVinculo> _sugestoes = [];

    public IReadOnlyList<SugestaoVinculo> Sugestoes => _sugestoes.AsReadOnly();

    public Task EntregarAsync(SugestaoVinculo sugestao, CancellationToken cancellationToken)
    {
        _sugestoes.Add(sugestao);
        return Task.CompletedTask;
    }
}
