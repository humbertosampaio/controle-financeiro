using ControleFinanceiro.AppHost.Resources;

namespace ControleFinanceiro.WebApi.Tests.Infraestrutura;

public sealed class PostgresImagemTests
{
    [Fact]
    public void Completa_Quando_ComparadaAoDockerfile_Deve_SerAImagemDoFrom()
    {
        // Num PR do Dependabot que atualiza o Dockerfile, este teste falha e aponta a constante a atualizar.
        string dockerfile = Path.Combine(AppContext.BaseDirectory, "Infraestrutura", "postgres.Dockerfile");
        string from = File.ReadLines(dockerfile)
            .Select(linha => linha.Trim())
            .Single(linha => linha.StartsWith("FROM ", StringComparison.Ordinal));

        from["FROM ".Length..].Trim().Should().Be(
            PostgresImagem.Completa,
            "PostgresImagem.cs precisa acompanhar o FROM de src/ControleFinanceiro.AppHost/Resources/postgres.Dockerfile");
    }

    [Fact]
    public void Imagem_Quando_ComparadaAoIgnoreDoDependabot_Deve_SerODependencyName()
    {
        // O Dependabot só aplica o ignore de major quando o dependency-name é o nome com que ele chama a imagem.
        string dependabot = Path.Combine(AppContext.BaseDirectory, "Infraestrutura", "dependabot.yml");
        IEnumerable<string> blocoDocker = File.ReadLines(dependabot)
            .Select(linha => linha.Trim())
            .SkipWhile(linha => linha != "- package-ecosystem: docker")
            .Skip(1)
            .TakeWhile(linha => !linha.StartsWith("- package-ecosystem:", StringComparison.Ordinal));
        string dependencyName = blocoDocker
            .Single(linha => linha.StartsWith("- dependency-name:", StringComparison.Ordinal));

        dependencyName["- dependency-name:".Length..].Trim().Trim('"').Should().Be(
            PostgresImagem.Imagem,
            "o ignore do ecossistema docker em .github/dependabot.yml precisa usar o nome da imagem de PostgresImagem.cs");
    }
}
