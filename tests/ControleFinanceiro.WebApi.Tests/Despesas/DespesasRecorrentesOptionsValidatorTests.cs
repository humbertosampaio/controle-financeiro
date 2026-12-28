using ControleFinanceiro.WebApi.Endpoints.Despesas;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Despesas;

public sealed class DespesasRecorrentesOptionsValidatorTests
{
    public static readonly TheoryData<decimal> MargensValidas = new(0m, 20m, 100m);
    public static readonly TheoryData<decimal> MargensInvalidas = new(-0.01m, 100.01m);

    private readonly DespesasRecorrentesOptionsValidator _sut = new();

    [Theory]
    [MemberData(nameof(MargensValidas))]
    public void Validate_Quando_MargemNaFaixa_Deve_Passar(decimal margem)
    {
        TestValidationResult<DespesasRecorrentesOptions> resultado = _sut.TestValidate(
            new DespesasRecorrentesOptions { MargemValorPadrao = margem });

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_Quando_MargemAusente_Deve_RetornarErroNaMargem()
    {
        TestValidationResult<DespesasRecorrentesOptions> resultado = _sut.TestValidate(new DespesasRecorrentesOptions());

        resultado.ShouldHaveValidationErrorFor(o => o.MargemValorPadrao);
    }

    [Theory]
    [MemberData(nameof(MargensInvalidas))]
    public void Validate_Quando_MargemForaDaFaixa_Deve_RetornarErroNaMargem(decimal margem)
    {
        TestValidationResult<DespesasRecorrentesOptions> resultado = _sut.TestValidate(
            new DespesasRecorrentesOptions { MargemValorPadrao = margem });

        resultado.ShouldHaveValidationErrorFor(o => o.MargemValorPadrao);
    }
}
