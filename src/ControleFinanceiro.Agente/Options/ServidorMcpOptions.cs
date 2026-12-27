namespace ControleFinanceiro.Agente.Options;

/// <summary>
/// A seção <c>Agente:Servidor</c>: onde o agente acha o servidor MCP. O campo preenchido decide o transporte, e só um
/// deles pode estar.
/// </summary>
public sealed class ServidorMcpOptions
{
    public const string Secao = "Agente:Servidor";

    /// <summary>O comando que publica o servidor, para as mensagens de quem não o acha ou o acha desatualizado.</summary>
    public const string ComandoPublicacao = "pwsh scripts/PublicarMcp.ps1";

    /// <summary>A DLL do servidor publicado por <c>pwsh scripts/PublicarMcp.ps1</c>, que o agente sobe por stdio.</summary>
    public string? CaminhoDll { get; set; }

    /// <summary>O endereço de um servidor por HTTP, ainda não suportado.</summary>
    public Uri? Url { get; set; }
}
