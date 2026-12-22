using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Worker.OpenFinance;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.Worker.Tests;

public sealed class SincronizacaoDiariaOptionsValidatorTests
{
    private readonly SincronizacaoDiariaOptionsValidator _sut = new();

    [Theory, DomainAutoData]
    public void Validate_Quando_Completas_Deve_Passar(Guid idUsuario)
    {
        TestValidationResult<SincronizacaoDiariaOptions> resultado = _sut.TestValidate(new SincronizacaoDiariaOptions { IdUsuario = idUsuario });

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_Quando_PadroesSecaoSemIdUsuario_Deve_RetornarErroNoIdUsuario()
    {
        TestValidationResult<SincronizacaoDiariaOptions> resultado = _sut.TestValidate(new SincronizacaoDiariaOptions());

        resultado
            .ShouldHaveValidationErrorFor(o => o.IdUsuario)
            .WithErrorMessage("'Id Usuario' deve ser informado.");
    }

    [Theory]
    [InlineDomainAutoData(0)]
    [InlineDomainAutoData(-1)]
    public void Validate_Quando_IntervaloNaoPositivo_Deve_RetornarErroNoIntervalo(int ticks, Guid idUsuario)
    {
        SincronizacaoDiariaOptions opcoes = new() { IdUsuario = idUsuario, Intervalo = TimeSpan.FromTicks(ticks) };

        TestValidationResult<SincronizacaoDiariaOptions> resultado = _sut.TestValidate(opcoes);

        resultado
            .ShouldHaveValidationErrorFor(o => o.Intervalo)
            .WithErrorMessage("'Intervalo' deve ser superior a '00:00:00'.");
    }

    [Theory, DomainAutoData]
    public void Validate_Quando_IntervaloMenorPositivo_Deve_NaoRetornarErroNoIntervalo(Guid idUsuario)
    {
        SincronizacaoDiariaOptions opcoes = new() { IdUsuario = idUsuario, Intervalo = TimeSpan.FromTicks(1) };

        TestValidationResult<SincronizacaoDiariaOptions> resultado = _sut.TestValidate(opcoes);

        resultado.ShouldNotHaveValidationErrorFor(o => o.Intervalo);
    }
}
