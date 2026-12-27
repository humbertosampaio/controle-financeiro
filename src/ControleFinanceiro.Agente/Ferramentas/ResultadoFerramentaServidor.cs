using ControleFinanceiro.Application.IA.Saida;
using CSharpFunctionalExtensions;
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
    /// O objeto JSON do texto, ou nulo quando o resultado não traz texto com um objeto JSON. É o caso da ferramenta que
    /// lançou no servidor: ela não lança aqui, e chega como um <see cref="JsonElement"/> com <c>isError</c>.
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

    /// <summary>
    /// A lista do <paramref name="campo"/> no <paramref name="conteudo"/> que o <see cref="Ler"/> devolveu, vazia inclusive.
    /// Sem ela, a falha traz a mensagem do <see cref="ErroParaModelo"/> ou, sem ele, só o nome da ferramenta.
    /// </summary>
    public static Result<JsonArray> LerLista(string ferramenta, JsonObject? conteudo, string campo)
    {
        if (conteudo?[campo] is JsonArray lista)
            return lista;

        return Result.Failure<JsonArray>(DescreverFalha(ferramenta, conteudo));
    }

    /// <summary>
    /// O <paramref name="conteudo"/> que o <see cref="Ler"/> devolveu, com o que foi pedido ou com um erro. Falha quando ele é
    /// nulo: a ferramenta não respondeu.
    /// </summary>
    public static Result<JsonObject> ConferirResposta(string ferramenta, JsonObject? conteudo) =>
        conteudo ?? Result.Failure<JsonObject>(DescreverFalha(ferramenta, conteudo));

    /// <summary>O texto do <paramref name="campo"/>. A falha tem a mesma mensagem da <see cref="LerLista"/>.</summary>
    public static Result<string> LerTexto(string ferramenta, JsonObject? conteudo, string campo)
    {
        if (conteudo?[campo] is JsonValue valor && valor.TryGetValue(out string? texto))
            return texto;

        return Result.Failure<string>(DescreverFalha(ferramenta, conteudo));
    }

    /// <summary>
    /// Sucesso quando o <paramref name="conteudo"/> que o <see cref="Ler"/> devolveu existe e não traz erro. A falha tem a
    /// mesma mensagem da <see cref="LerLista"/>.
    /// </summary>
    public static Result ConferirSucesso(string ferramenta, JsonObject? conteudo) =>
        Result.SuccessIf(conteudo is not null && conteudo[ErroParaModelo.Campos.Erro] is null, DescreverFalha(ferramenta, conteudo));

    private static string DescreverFalha(string ferramenta, JsonObject? conteudo)
    {
        return LerMensagemErro(conteudo) is string mensagem
            ? $"A ferramenta {ferramenta} do servidor MCP devolveu erro: {mensagem}"
            : $"A ferramenta {ferramenta} do servidor MCP falhou; veja o log do servidor.";
    }

    private static string? LerMensagemErro(JsonObject? conteudo)
    {
        return conteudo?[ErroParaModelo.Campos.Erro] is JsonObject erro
            && erro[ErroParaModelo.Campos.Mensagem] is JsonValue valor
            && valor.TryGetValue(out string? mensagem)
                ? mensagem
                : null;
    }
}
