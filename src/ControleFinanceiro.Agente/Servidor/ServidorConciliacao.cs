using ControleFinanceiro.Agente.Options;
using ControleFinanceiro.Application;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;

namespace ControleFinanceiro.Agente.Servidor;

/// <summary>
/// Conecta o agente ao servidor MCP. É o único lugar que conhece o transporte: hoje, o stdio, que sobe o servidor
/// publicado pela <see cref="ServidorMcpOptions.CaminhoDll"/>. O servidor lê os próprios User Secrets (a conexão e o
/// usuário), e quem conecta fecha o cliente, o que encerra o processo.
/// </summary>
public sealed class ServidorConciliacao
{
    private const string NomeCliente = "agente-conciliacao";

    private readonly ServidorMcpOptions _opcoes;

    public ServidorConciliacao(IOptions<ServidorMcpOptions> opcoes)
    {
        _opcoes = opcoes.Value;
    }

    /// <exception cref="NotSupportedException">Sem a DLL, que a validação das opções já exige na partida.</exception>
    public Task<McpClient> ConectarAsync(CancellationToken cancellationToken) =>
        ConectarAsync(ambiente: new Dictionary<string, string?>(), cancellationToken);

    /// <summary>
    /// Conecta ao servidor com a ferramenta que grava as sugestões sem perguntar, pela flag
    /// <see cref="Features.VinculoAutomatico"/>, como variável de ambiente do processo. Só para a conciliação com limiar.
    /// </summary>
    /// <exception cref="NotSupportedException">Sem a DLL, que a validação das opções já exige na partida.</exception>
    public Task<McpClient> ConectarComVinculoAutomaticoAsync(CancellationToken cancellationToken) =>
        ConectarAsync(LigarFeature(Features.VinculoAutomatico), cancellationToken);

    /// <summary>
    /// Conecta ao servidor em modo de avaliação: só leitura, com os vínculos do usuário com as despesas previstas
    /// reabertos e o gabarito. A flag <see cref="Features.ModoAvaliacao"/> vai como variável de ambiente do processo, que
    /// herda o resto do ambiente.
    /// </summary>
    /// <exception cref="NotSupportedException">Sem a DLL, que a validação das opções já exige na partida.</exception>
    public Task<McpClient> ConectarReabertoAsync(CancellationToken cancellationToken) =>
        ConectarAsync(LigarFeature(Features.ModoAvaliacao), cancellationToken);

    private static Dictionary<string, string?> LigarFeature(string feature) =>
        new() { [Features.ObterVariavelAmbiente(feature)] = bool.TrueString };

    private async Task<McpClient> ConectarAsync(Dictionary<string, string?> ambiente, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(_opcoes.CaminhoDll))
            throw new NotSupportedException("Só o transporte stdio, pela DLL publicada, é suportado.");

        StdioClientTransport transporte = new(new StdioClientTransportOptions
        {
            Name = NomeCliente,
            Command = "dotnet",
            Arguments = [_opcoes.CaminhoDll],
            EnvironmentVariables = ambiente,
        });

        return await McpClient.CreateAsync(transporte, cancellationToken: cancellationToken);
    }
}
