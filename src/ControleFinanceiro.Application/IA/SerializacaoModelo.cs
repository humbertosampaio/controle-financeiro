using ModelContextProtocol;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA;

/// <summary>
/// As opções com que o retorno das ferramentas vai ao modelo, no servidor MCP e nas ferramentas locais do agente: as do
/// SDK do MCP, sem as propriedades nulas. Desde a 2.4.1, as opções padrão do SDK escrevem os nulos, e o envelope de falha
/// levaria os campos vazios junto do erro.
/// </summary>
public static class SerializacaoModelo
{
    public static JsonSerializerOptions Opcoes { get; } = new(McpJsonUtilities.DefaultOptions)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}
