namespace ControleFinanceiro.Mcp.Tests.Infraestrutura;

/// <summary>
/// Define variáveis de ambiente no processo de teste e devolve os valores anteriores no <see cref="Dispose"/>. Um processo
/// do servidor que o código testado sobe sozinho herda o ambiente, e as variáveis vencem os User Secrets da máquina: é
/// assim que o agente sobe o servidor contra o banco do container. Seguro porque só a <see cref="AgenteCollection"/> o usa,
/// e ela não roda testes em paralelo; ela grava as chaves do <see cref="ServidorMcpFixture.AmbienteServidor"/>, que os
/// processos das outras coleções recebem todas explicitamente, e o valor herdado não vence o deles.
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
