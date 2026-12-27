namespace ControleFinanceiro.Mcp.Ferramentas;

/// <summary>As chaves da meta das ferramentas que o cliente MCP entende.</summary>
internal static class MetaFerramenta
{
    /// <summary>O Claude Code no terminal pede a aprovação do usuário a cada chamada da ferramenta que a traz.</summary>
    public const string ExigeInteracaoUsuario = "anthropic/requiresUserInteraction";
}
