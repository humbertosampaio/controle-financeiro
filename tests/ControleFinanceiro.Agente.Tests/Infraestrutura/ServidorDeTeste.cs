using ControleFinanceiro.Application.IA;
using Microsoft.Extensions.AI;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Agente.Tests.Infraestrutura;

/// <summary>
/// As ferramentas do servidor como a <see cref="ModelContextProtocol.Client.McpClientTool" /> as entrega:
/// uma <see cref="AIFunction"/> que devolve o <see cref="TextContent"/> com o JSON do tipo de saída.
/// Só com as chaves que o agente lê.
/// </summary>
internal static class ServidorDeTeste
{
    public static JsonObject TransacoesListadas(params Guid[] ids)
    {
        return new JsonObject { ["transacoes"] = new JsonArray(ids.Select(id => (JsonNode)new JsonObject { ["id"] = id }).ToArray()) };
    }

    public static JsonObject DespesasListadas(params Guid[] ids)
    {
        JsonNode[] despesas = ids
            .Select(id => (JsonNode)new JsonObject { ["despesa"] = new JsonObject { ["id"] = id } })
            .ToArray();

        return new JsonObject { ["despesasPendentes"] = new JsonArray(despesas) };
    }

    /// <summary>O gabarito com um par por item, com as marcas de cada um.</summary>
    public static JsonObject VinculosConciliados(params (Guid IdTransacao, Guid IdDespesa, bool DespesaNoMes, bool TransacaoNoMes, bool ApenasDocumento)[] pares)
    {
        JsonNode[] vinculos = pares
            .Select(par => (JsonNode)new JsonObject
            {
                ["idTransacao"] = par.IdTransacao,
                ["idDespesa"] = par.IdDespesa,
                ["despesaNoMes"] = par.DespesaNoMes,
                ["transacaoNoMes"] = par.TransacaoNoMes,
                ["apenasDocumento"] = par.ApenasDocumento,
            })
            .ToArray();

        return new JsonObject { ["vinculos"] = new JsonArray(vinculos) };
    }

    /// <summary>A prévia que aceita o par: devolve o vínculo, sem o erro.</summary>
    public static AIFunction PreverVinculoAceito() => Ferramenta(Tools.PreverVinculo, new JsonObject { ["resumo"] = "resumo" });

    /// <summary>A prévia que recusa o par, como a despesa já paga.</summary>
    public static AIFunction PreverVinculoComErro()
    {
        return Ferramenta(Tools.PreverVinculo, new JsonObject { ["erro"] = new JsonObject { ["mensagem"] = "A despesa já está paga." } });
    }

    /// <summary>
    /// Uma ferramenta do servidor que devolve sempre o <paramref name="conteudo"/>. O resultado sai como está, sem a
    /// serialização que o <see cref="AIFunctionFactory"/> faria, como na ferramenta real.
    /// </summary>
    public static AIFunction Ferramenta(string nome, JsonObject conteudo)
    {
        TextContent resultado = new(conteudo.ToJsonString());

        return AIFunctionFactory.Create(
            () => resultado,
            new AIFunctionFactoryOptions { Name = nome, MarshalResult = (valor, _, _) => new ValueTask<object?>(valor) });
    }
}
