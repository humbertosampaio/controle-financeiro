using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Application.IA;
using CSharpFunctionalExtensions;
using ModelContextProtocol.Client;

namespace ControleFinanceiro.Agente.Ferramentas;

/// <summary>
/// A lista fechada das ferramentas do servidor que o agente usa: as duas listagens, que o modelo recebe, e a prévia do
/// vínculo, que só o agente chama. Todas são de leitura; nenhuma <c>confirmar_*</c> entra.
/// </summary>
public static class FerramentasPermitidas
{
    public static IReadOnlyList<string> Leitura { get; } = [Tools.ListarTransacoesSemVinculo, Tools.ListarDespesasPendentes];

    public const string PreverVinculo = Tools.PreverVinculo;

    /// <summary>
    /// Das ferramentas que o servidor anuncia, só as da lista. Falha quando uma delas falta ou não vem marcada como só
    /// leitura, para o agente não chamar uma ferramenta que grava.
    /// </summary>
    public static Result<FerramentasConciliacao> Selecionar(IEnumerable<McpClientTool> anunciadas)
    {
        Dictionary<string, McpClientTool> porNome = anunciadas.ToDictionary(ferramenta => ferramenta.Name);

        foreach (string nome in Leitura.Append(PreverVinculo))
        {
            if (!porNome.TryGetValue(nome, out McpClientTool? ferramenta))
                return Result.Failure<FerramentasConciliacao>($"O servidor MCP não anuncia a ferramenta {nome}.");
            if (ferramenta.ProtocolTool.Annotations?.ReadOnlyHint != true)
                return Result.Failure<FerramentasConciliacao>($"O servidor MCP não anuncia a ferramenta {nome} como só leitura.");
        }

        McpClientTool[] leitura = Leitura.Select(nome => porNome[nome]).ToArray();
        return new FerramentasConciliacao(leitura, porNome[PreverVinculo]);
    }
}
