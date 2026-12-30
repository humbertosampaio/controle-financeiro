namespace ControleFinanceiro.Application.Abstractions;

/// <summary>Quantos eventos esperam o worker, cada um numa contagem só.</summary>
/// <param name="QuantidadePendentesSemFalha">Os não processados que ainda não falharam.</param>
/// <param name="QuantidadePendentesComFalha">
/// Os não processados que já falharam ao menos uma vez, inclusive os que o worker deixou de tentar.
/// </param>
public sealed record EventosPendentesDto(int QuantidadePendentesSemFalha, int QuantidadePendentesComFalha)
{
    public static readonly EventosPendentesDto Nenhum = new(QuantidadePendentesSemFalha: 0, QuantidadePendentesComFalha: 0);
}
