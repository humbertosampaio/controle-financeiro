using FluentValidation.TestHelper;

namespace ControleFinanceiro.Worker.Tests;

public sealed class ProcessamentoOutboxOptionsValidatorTests
{
    private readonly ProcessamentoOutboxOptionsValidator _sut = new();

    [Fact]
    public void Validate_Quando_PadroesSecao_Deve_Passar()
    {
        TestValidationResult<ProcessamentoOutboxOptions> resultado = _sut.TestValidate(new ProcessamentoOutboxOptions());

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_Quando_IntervaloNaoPositivo_Deve_RetornarErroNoIntervalo(int ticks)
    {
        ProcessamentoOutboxOptions opcoes = new() { Intervalo = TimeSpan.FromTicks(ticks) };

        TestValidationResult<ProcessamentoOutboxOptions> resultado = _sut.TestValidate(opcoes);

        resultado
            .ShouldHaveValidationErrorFor(o => o.Intervalo)
            .WithErrorMessage("'Intervalo' deve ser superior a '00:00:00'.");
    }

    [Fact]
    public void Validate_Quando_IntervaloMenorPositivo_Deve_NaoRetornarErroNoIntervalo()
    {
        ProcessamentoOutboxOptions opcoes = new() { Intervalo = TimeSpan.FromTicks(1) };

        TestValidationResult<ProcessamentoOutboxOptions> resultado = _sut.TestValidate(opcoes);

        resultado.ShouldNotHaveValidationErrorFor(o => o.Intervalo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_Quando_FalhasMaximasNaoPositivas_Deve_RetornarErroNasFalhasMaximas(int falhasMaximas)
    {
        ProcessamentoOutboxOptions opcoes = new() { FalhasMaximas = falhasMaximas };

        TestValidationResult<ProcessamentoOutboxOptions> resultado = _sut.TestValidate(opcoes);

        resultado
            .ShouldHaveValidationErrorFor(o => o.FalhasMaximas)
            .WithErrorMessage("'Falhas Maximas' deve ser superior a '0'.");
    }

    [Fact]
    public void Validate_Quando_UmaFalhaMaxima_Deve_NaoRetornarErroNasFalhasMaximas()
    {
        ProcessamentoOutboxOptions opcoes = new() { FalhasMaximas = 1 };

        TestValidationResult<ProcessamentoOutboxOptions> resultado = _sut.TestValidate(opcoes);

        resultado.ShouldNotHaveValidationErrorFor(o => o.FalhasMaximas);
    }
}
