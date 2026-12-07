using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Saida;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

/// <summary>
/// O payload de um tipo de saída, comparado como JSON porque o encoder padrão escapa acentos e <c>·</c>. Serializa com as
/// <see cref="SerializacaoModelo.Opcoes"/>, as mesmas do servidor e do agente, que omitem as propriedades nulas, e por
/// isso os tipos de saída não marcam cada uma.
/// </summary>
internal static class SaidaSerializada
{
    extension(ISaidaModelo saida)
    {
        public JsonObject Serializar()
        {
            return JsonSerializer.SerializeToNode(saida, saida.GetType(), SerializacaoModelo.Opcoes)!.AsObject();
        }
    }
}
