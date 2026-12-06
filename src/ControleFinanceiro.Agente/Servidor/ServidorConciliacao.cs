using ControleFinanceiro.Agente.Options;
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
    public async Task<McpClient> ConectarAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(_opcoes.CaminhoDll))
            throw new NotSupportedException("Só o transporte stdio, pela DLL publicada, é suportado.");

        StdioClientTransport transporte = new(new StdioClientTransportOptions
        {
            Name = NomeCliente,
            Command = "dotnet",
            Arguments = [_opcoes.CaminhoDll],
        });

        return await McpClient.CreateAsync(transporte, cancellationToken: cancellationToken);
    }
}
