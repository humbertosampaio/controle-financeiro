using ControleFinanceiro.Agente.Avaliacao;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Application.IA;
using CSharpFunctionalExtensions;
using ModelContextProtocol.Client;

namespace ControleFinanceiro.Agente.Ferramentas;

/// <summary>
/// A lista fechada das ferramentas do servidor que o agente usa: as duas listagens, que o modelo recebe, a prévia do
/// vínculo e, na avaliação, o gabarito, que só o agente chama. Todas são de leitura; nenhuma <c>confirmar_*</c> entra.
/// </summary>
public static class FerramentasPermitidas
{
    public static IReadOnlyList<string> Leitura { get; } = [Tools.ListarTransacoesSemVinculo, Tools.ListarDespesasPendentes];

    public const string PreverVinculo = Tools.PreverVinculo;

    /// <summary>O gabarito da avaliação: só o agente o chama, e ele nunca entra na <see cref="Leitura"/>.</summary>
    public const string Gabarito = Tools.ListarVinculosConciliados;

    /// <summary>
    /// Das ferramentas que o servidor anuncia, só as da lista. Falha quando uma delas falta ou não vem marcada como só
    /// leitura, para o agente não chamar uma ferramenta que grava.
    /// </summary>
    public static Result<FerramentasConciliacao> Selecionar(IEnumerable<McpClientTool> anunciadas)
    {
        Dictionary<string, McpClientTool> porNome = anunciadas.ToDictionary(ferramenta => ferramenta.Name);

        return Conferir(porNome, Leitura.Append(PreverVinculo))
            .Map(() => Conciliacao(porNome));
    }

    /// <summary>As da <see cref="Selecionar"/> e o gabarito, do servidor em modo de avaliação, com a mesma recusa.</summary>
    public static Result<FerramentasAvaliacao> SelecionarParaAvaliacao(IEnumerable<McpClientTool> anunciadas)
    {
        Dictionary<string, McpClientTool> porNome = anunciadas.ToDictionary(ferramenta => ferramenta.Name);

        return Conferir(porNome, Leitura.Append(PreverVinculo).Append(Gabarito))
            .Map(() => new FerramentasAvaliacao(Conciliacao(porNome), porNome[Gabarito]));
    }

    private static Result Conferir(Dictionary<string, McpClientTool> porNome, IEnumerable<string> nomes)
    {
        foreach (string nome in nomes)
        {
            if (!porNome.TryGetValue(nome, out McpClientTool? ferramenta))
                return Result.Failure($"O servidor MCP não anuncia a ferramenta {nome}.");
            if (ferramenta.ProtocolTool.Annotations?.ReadOnlyHint != true)
                return Result.Failure($"O servidor MCP não anuncia a ferramenta {nome} como só leitura.");
        }

        return Result.Success();
    }

    private static FerramentasConciliacao Conciliacao(Dictionary<string, McpClientTool> porNome)
    {
        McpClientTool[] leitura = Leitura.Select(nome => porNome[nome]).ToArray();
        return new FerramentasConciliacao(leitura, porNome[PreverVinculo]);
    }
}
