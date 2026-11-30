namespace ControleFinanceiro.Agente.Options;

/// <summary>A seção <c>Agente</c> da configuração.</summary>
public sealed class AgenteOptions
{
    public const string Secao = "Agente";

    /// <summary>O modelo da Claude API que conduz a conciliação.</summary>
    public required string Modelo { get; set; }

    /// <summary>Quantas idas ao modelo uma conciliação aceita antes de falhar.</summary>
    public int MaximoIteracoes { get; set; } = 30;

    /// <summary>O limite de tokens de cada resposta do modelo.</summary>
    public int MaximoTokens { get; set; } = 4096;
}
