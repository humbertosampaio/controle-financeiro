namespace ControleFinanceiro.Application.Conciliacao;

/// <summary>
/// O modo do servidor MCP para a avaliação do agente: só leitura, com a conciliação da despesa prevista reaberta em
/// memória. O servidor lê a <see cref="Chave"/> da configuração, e o agente a passa como <see cref="VariavelAmbiente"/>
/// do processo dele. Constantes, para entrarem embutidas na compilação de quem as usa.
/// </summary>
public static class ModoAvaliacao
{
    private const string Secao = "Mcp";
    private const string Nome = "ReabrirConciliacao";

    public const string Chave = Secao + ":" + Nome;

    /// <summary>A <see cref="Chave"/> como variável de ambiente, com o <c>__</c> que separa as seções nela.</summary>
    public const string VariavelAmbiente = Secao + "__" + Nome;
}
