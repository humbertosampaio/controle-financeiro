using ControleFinanceiro.AppHost.Resources;

namespace ControleFinanceiro.WebApi.Tests.Infraestrutura;

public sealed class SeqImagemTests
{
    [Fact]
    public void Completa_Quando_ComparadaAoDockerfile_Deve_SerAImagemDoFrom()
    {
        // Num PR do Dependabot que atualiza o Dockerfile, este teste falha e aponta a constante a atualizar.
        string dockerfile = Path.Combine(AppContext.BaseDirectory, "Infraestrutura", "seq.Dockerfile");
        string from = File.ReadLines(dockerfile)
            .Select(linha => linha.Trim())
            .Single(linha => linha.StartsWith("FROM ", StringComparison.Ordinal));

        from["FROM ".Length..].Trim().Should().Be(
            SeqImagem.Completa,
            "SeqImagem.cs precisa acompanhar o FROM de src/ControleFinanceiro.AppHost/Resources/seq.Dockerfile");
    }
}
