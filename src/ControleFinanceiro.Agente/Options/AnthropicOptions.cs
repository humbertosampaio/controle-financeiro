namespace ControleFinanceiro.Agente.Options;

/// <summary>A seção <c>Anthropic</c>, que fica nos User Secrets do host.</summary>
public sealed class AnthropicOptions
{
    public const string Secao = "Anthropic";

    public required string ApiKey { get; set; }
}
