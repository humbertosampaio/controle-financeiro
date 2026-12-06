using Microsoft.Extensions.AI;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Agente.Ferramentas;

/// <summary>
/// Lê o JSON que uma ferramenta do servidor escreveu. A <see cref="ModelContextProtocol.Client.McpClientTool"/> devolve o
/// texto do resultado como <see cref="TextContent"/>, e o texto é o tipo de saída que o servidor montou. É o único tipo,
/// fora da conversa, que lê um <see cref="TextContent"/>: ele não monta mensagem nem fala com o modelo.
/// </summary>
public static class ResultadoFerramentaServidor
{
    /// <summary>
    /// O objeto JSON do texto, ou nulo quando o resultado não traz texto com um objeto JSON, como a resposta fixa de uma
    /// ferramenta que lançou.
    /// </summary>
    public static JsonObject? Ler(object? resultado)
    {
        string? texto = resultado switch
        {
            TextContent conteudo => conteudo.Text,
            IEnumerable<AIContent> conteudos => conteudos.OfType<TextContent>().FirstOrDefault()?.Text,
            _ => null,
        };
        if (texto is null)
            return null;

        try
        {
            return JsonNode.Parse(texto) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
