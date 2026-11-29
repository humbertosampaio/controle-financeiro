namespace ControleFinanceiro.AppHost.Resources;

/// <summary>
/// Imagem do Postgres usada pelo AppHost e pelos testes de integração. A mesma referência está em
/// <c>postgres.Dockerfile</c>, que o Dependabot observa; um teste confere que as duas batem. Uma
/// major nova não sobe sobre o volume local da anterior: subir de major é recriar o volume
/// <c>postgres-volume</c>.
/// </summary>
internal static class PostgresImagem
{
    internal const string Registro = "docker.io";
    internal const string Imagem = "library/postgres";
    internal const string Tag = "19.0";

    internal const string Completa = $"{Registro}/{Imagem}:{Tag}";
}
