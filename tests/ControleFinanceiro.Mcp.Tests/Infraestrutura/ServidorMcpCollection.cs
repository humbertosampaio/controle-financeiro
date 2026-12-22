namespace ControleFinanceiro.Mcp.Tests.Infraestrutura;

/// <summary>
/// As classes de teste do servidor e das ferramentas entram nesta collection e dividem o mesmo container; as do agente
/// ficam na <see cref="AgenteCollection"/>.
/// </summary>
[CollectionDefinition(Nome)]
public sealed class ServidorMcpCollection : ICollectionFixture<ServidorMcpFixture>
{
    public const string Nome = "ServidorMcp";
}
