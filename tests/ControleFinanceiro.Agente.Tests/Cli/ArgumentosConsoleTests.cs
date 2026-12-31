using ControleFinanceiro.Agente.Cli;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;
using System.ComponentModel.DataAnnotations;

namespace ControleFinanceiro.Agente.Tests.Cli;

public sealed class ArgumentosConsoleTests
{
    [Theory, DomainAutoData]
    public void Ler_Quando_MesEAno_Deve_Conciliar(MesReferencia mes)
    {
        Result<ArgumentosConsole> result = ArgumentosConsole.Ler([$"{mes.Mes}", $"{mes.Ano}"]);

        result.Should().Succeed().Which.Should().Be(new ArgumentosConsole(EhAvaliacao: false, mes.Periodo));
    }

    [Theory, DomainAutoData]
    public void Ler_Quando_ComandoAvaliar_Deve_Avaliar(MesReferencia mes)
    {
        Result<ArgumentosConsole> result = ArgumentosConsole.Ler(["avaliar", $"{mes.Mes}", $"{mes.Ano}"]);

        result.Should().Succeed().Which.Should().Be(new ArgumentosConsole(EhAvaliacao: true, mes.Periodo));
    }

    [Theory, DomainAutoData]
    public void Ler_Quando_AvaliarPeriodo_Deve_IrDoPrimeiroDiaDoInicioAoUltimoDoFim(MesReferencia mesInicial, [Range(1, 24)] int mesesDepois)
    {
        MesReferencia mesFinal = mesInicial.Posterior(mesesDepois);

        Result<ArgumentosConsole> result = ArgumentosConsole.Ler(["avaliar", $"{mesInicial.Mes}", $"{mesInicial.Ano}", $"{mesFinal.Mes}", $"{mesFinal.Ano}"]);

        result.Should().Succeed().Which.Should().Be(new ArgumentosConsole(EhAvaliacao: true, mesInicial.Periodo.Unir(mesFinal.Periodo)));
    }

    [Theory, DomainAutoData]
    public void Ler_Quando_PeriodoDeApenasUmMes_Deve_SerIgualAoUsoDeUmMes(MesReferencia mes)
    {
        Result<ArgumentosConsole> result = ArgumentosConsole.Ler(["avaliar", $"{mes.Mes}", $"{mes.Ano}", $"{mes.Mes}", $"{mes.Ano}"]);

        result.Should().Succeed().Which.Should().Be(ArgumentosConsole.Ler(["avaliar", $"{mes.Mes}", $"{mes.Ano}"]).Value);
    }

    [Fact]
    public void Ler_Quando_PeriodoViraOAno_Deve_AceitarOMesFinalMenor()
    {
        Result<ArgumentosConsole> result = ArgumentosConsole.Ler(["avaliar", "11", "2025", "2", "2026"]);

        Periodo esperado = Periodo.Criar(new DateOnly(2025, 11, 1), new DateOnly(2026, 2, 28)).Value;
        result.Should().Succeed().Which.Periodo.Should().Be(esperado);
    }

    [Fact]
    public void Ler_Quando_PeriodoInvertido_Deve_FalharComOMotivo()
    {
        ArgumentosConsole.Ler(["avaliar", "6", "2026", "3", "2026"]).Should().FailWith("O início do período não pode ser depois do fim.");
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
    [InlineData("3", "2026", "6", "2026")]
    [InlineData("avaliar", "2026")]
    [InlineData("avaliar", "3", "2026", "6")]
    [InlineData("avaliar", "3", "2026", "6", "26")]
    [InlineData("avaliar", "3", "2026", "6", "2026", "9")]
    public void Ler_Quando_ForaDoFormato_Deve_FalharComOUso(params string[] argumentos)
    {
        ArgumentosConsole.Ler(argumentos).Should().FailWith(
            "Uso: ControleFinanceiro.Agente.Cli <mes> <ano> ou ControleFinanceiro.Agente.Cli avaliar <mes> <ano> [<mesFinal> <anoFinal>], com os anos de quatro dígitos");
    }
}
