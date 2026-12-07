using ControleFinanceiro.Application.IA.Saida;
using ModelContextProtocol;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

/// <summary>
/// O payload de um tipo de saída, comparado como JSON porque o encoder padrão escapa acentos e <c>·</c>. Serializa com as
/// mesmas opções com que o servidor registra as ferramentas: as do SDK do MCP sem as propriedades nulas, e por isso os
/// tipos de saída não marcam cada uma. Que o servidor as usa, confere o teste da falha do <c>ListarDespesasPendentesTool</c>.
/// </summary>
internal static class SaidaSerializada
{
    private static readonly JsonSerializerOptions _opcoes = new(McpJsonUtilities.DefaultOptions)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    extension(ISaidaModelo saida)
    {
        public JsonObject Serializar()
        {
            return JsonSerializer.SerializeToNode(saida, saida.GetType(), _opcoes)!.AsObject();
        }
    }
}
