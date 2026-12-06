namespace ControleFinanceiro.Mcp.Tests.Infraestrutura;

/// <summary>
/// Define variáveis de ambiente no processo de teste e devolve os valores anteriores no <see cref="Dispose"/>. Um processo
/// do servidor que o código testado sobe sozinho herda o ambiente, e as variáveis vencem os User Secrets da máquina: é
/// assim que o agente sobe o servidor contra o banco do container. Seguro porque as classes da <c>Mcp.Tests</c> estão
/// todas na <see cref="ServidorMcpCollection"/>, que não roda testes em paralelo.
/// </summary>
internal sealed class AmbienteProcesso : IDisposable
{
    private readonly Dictionary<string, string?> _anteriores;

    public AmbienteProcesso(IReadOnlyDictionary<string, string?> variaveis)
    {
        _anteriores = variaveis.Keys.ToDictionary(variavel => variavel, Environment.GetEnvironmentVariable);
        foreach ((string variavel, string? valor) in variaveis)
            Environment.SetEnvironmentVariable(variavel, valor);
    }

    public void Dispose()
    {
        foreach ((string variavel, string? valor) in _anteriores)
            Environment.SetEnvironmentVariable(variavel, valor);
    }
}
