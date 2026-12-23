using ControleFinanceiro.Agente.Cli;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Agente.Tests.Cli;

public sealed class ArgumentosConsoleTests
{
    [Theory, DomainAutoData]
    public void Ler_Quando_MesEAno_Deve_Conciliar(MesReferencia mes)
    {
        Result<ArgumentosConsole> result = ArgumentosConsole.Ler([$"{mes.Mes}", $"{mes.Ano}"]);

        result.Should().Succeed().Which.Should().Be(new ArgumentosConsole(EhAvaliacao: false, mes));
    }

    [Theory, DomainAutoData]
    public void Ler_Quando_ComandoAvaliar_Deve_Avaliar(MesReferencia mes)
    {
        Result<ArgumentosConsole> result = ArgumentosConsole.Ler(["avaliar", $"{mes.Mes}", $"{mes.Ano}"]);

        result.Should().Succeed().Which.Should().Be(new ArgumentosConsole(EhAvaliacao: true, mes));
    }

    /// <summary>O mês e o ano trocados, o engano que mandou o mês 2026 à conversa (#264).</summary>
    [Fact]
    public void Ler_Quando_MesInvalido_Deve_FalharComOMotivo()
    {
        ArgumentosConsole.Ler(["2026", "3"]).Should().FailWith("Mês deve estar entre 1 e 12. Valor fornecido: 2026");
    }

    [Theory]
    [InlineData]
    [InlineData("3")]
    [InlineData("março", "2026")]
    [InlineData("3", "dois mil")]
    [InlineData("3", "26")]
    [InlineData("3", "2026", "avaliar")]
    [InlineData("conciliar", "3", "2026")]
    [InlineData("avaliar", "2026")]
    public void Ler_Quando_ForaDoFormato_Deve_FalharComOUso(params string[] argumentos)
    {
        ArgumentosConsole.Ler(argumentos).Should().FailWith("Uso: ControleFinanceiro.Agente.Cli [avaliar] <mes> <ano>, com o ano de quatro dígitos");
    }
}
