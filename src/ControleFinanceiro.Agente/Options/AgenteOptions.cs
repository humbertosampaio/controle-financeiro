using ControleFinanceiro.Domain.Sugestoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Agente.Options;

/// <summary>A seção <c>Agente</c> da configuração.</summary>
public sealed record AgenteOptions
{
    public const string Secao = "Agente";

    /// <summary>O modelo da Claude API que conduz a conciliação.</summary>
    public string Modelo { get; init; } = string.Empty;

    /// <summary>Quantas idas ao modelo uma conciliação aceita antes de falhar.</summary>
    public int MaximoIteracoes { get; init; } = 30;

    /// <summary>O limite de tokens de cada resposta do modelo.</summary>
    public int MaximoTokens { get; init; } = 4096;

    /// <summary>
    /// O nome do <see cref="NivelConfianca"/> a partir do qual a sugestão vira vínculo sem perguntar. Vazio desliga o
    /// vínculo automático.
    /// </summary>
    public string? LimiarVinculoAutomatico { get; init; }

    /// <summary>
    /// O nível do <see cref="LimiarVinculoAutomatico"/>, sem diferenciar maiúsculas nem acentos. Sem valor quando ele está
    /// vazio ou não é um nível que <see cref="NivelConfianca.PermiteVinculoAutomatico"/>.
    /// </summary>
    public Maybe<NivelConfianca> ObterLimiarVinculoAutomatico()
    {
        return LeituraSmartEnum
            .LerPeloNome<NivelConfianca>(LimiarVinculoAutomatico)
            .Where(nivel => nivel.PermiteVinculoAutomatico);
    }
}
