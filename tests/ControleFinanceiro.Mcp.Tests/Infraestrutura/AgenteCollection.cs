namespace ControleFinanceiro.Mcp.Tests.Infraestrutura;

/// <summary>
/// Os testes do agente, com outra <see cref="ServidorMcpFixture"/> e o Postgres dela, em paralelo com a
/// <see cref="ServidorMcpCollection"/>. Ficam juntos porque todos gravam no ambiente do processo de teste pelo
/// <see cref="AmbienteProcesso"/>, que só é seguro com um uso por vez.
/// </summary>
[CollectionDefinition(Nome)]
public sealed class AgenteCollection : ICollectionFixture<ServidorMcpFixture>
{
    public const string Nome = "Agente";
}
