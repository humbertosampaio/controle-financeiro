using ControleFinanceiro.Agente.Avaliacao;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Options;
using ControleFinanceiro.Application.IA;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;

namespace ControleFinanceiro.Agente.Ferramentas;

/// <summary>
/// A lista fechada das ferramentas do servidor que o agente usa: as duas listagens, que o modelo recebe, a prévia do
/// vínculo e, na avaliação, o gabarito, que só o agente chama. Todas são de leitura.
/// As que gravam, <see cref="VinculoAutomatico"/> e <see cref="ConfirmacaoVinculo"/>, têm seleção à parte e nunca chegam à
/// conversa.
/// </summary>
public static class FerramentasPermitidas
{
    public static IReadOnlyList<string> Leitura { get; } = [Tools.ListarTransacoesSemVinculo, Tools.ListarDespesasPendentes];

    public const string PreverVinculo = Tools.PreverVinculo;

    /// <summary>O gabarito da avaliação: só o agente o chama, e ele nunca entra na <see cref="Leitura"/>.</summary>
    public const string Gabarito = Tools.ListarVinculosConfirmados;

    /// <summary>A que grava a sugestão sem perguntar: só o código do agente a chama, depois da conversa.</summary>
    public const string VinculoAutomatico = Tools.VincularAutomaticamente;

    /// <summary>A que grava o vínculo que o usuário escolheu: só o código do agente a chama, depois da conversa.</summary>
    public const string ConfirmacaoVinculo = Tools.ConfirmarVinculo;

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

    /// <summary>
    /// A ferramenta que grava as sugestões, do servidor iniciado com o vínculo automático. Falha quando ele não a anuncia,
    /// como o publicado antes de ela existir.
    /// </summary>
    public static Result<AIFunction> SelecionarVinculoAutomatico(IEnumerable<McpClientTool> anunciadas)
    {
        return SelecionarQueGrava(anunciadas, VinculoAutomatico);
    }

    /// <summary>A ferramenta que grava o vínculo escolhido pelo usuário. Falha quando o servidor não a anuncia.</summary>
    public static Result<AIFunction> SelecionarConfirmacaoVinculo(IEnumerable<McpClientTool> anunciadas) =>
        SelecionarQueGrava(anunciadas, ConfirmacaoVinculo);

    private static Result<AIFunction> SelecionarQueGrava(IEnumerable<McpClientTool> anunciadas, string nome)
    {
        McpClientTool? ferramenta = anunciadas.FirstOrDefault(anunciada => anunciada.Name == nome);

        return ferramenta is null
            ? Result.Failure<AIFunction>($"{DescreverNaoAnunciada(nome)} Publique o servidor com {ServidorMcpOptions.ComandoPublicacao}.")
            : ferramenta;
    }

    private static string DescreverNaoAnunciada(string nome) => $"O servidor MCP não anuncia a ferramenta {nome}.";

    private static Result Conferir(Dictionary<string, McpClientTool> porNome, IEnumerable<string> nomes)
    {
        foreach (string nome in nomes)
        {
            if (!porNome.TryGetValue(nome, out McpClientTool? ferramenta))
                return Result.Failure(DescreverNaoAnunciada(nome));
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
