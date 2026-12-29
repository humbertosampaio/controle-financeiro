using ControleFinanceiro.WebApi.Endpoints.Despesas;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Despesas;

public sealed class InicioRecorrenteDtoValidatorTests
{
    private readonly InicioRecorrenteDtoValidator _sut = new();

    [Fact]
    public void Validate_Quando_InicioNoLimite_Deve_Passar()
    {
        TestValidationResult<InicioRecorrenteDto> resultado = _sut.TestValidate(new InicioRecorrenteDto { Ano = 1970, Mes = 1 });

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_Quando_InicioAnteriorA1970_Deve_RetornarErroNoAno()
    {
        TestValidationResult<InicioRecorrenteDto> resultado = _sut.TestValidate(new InicioRecorrenteDto { Ano = 1969, Mes = 12 });

        resultado.ShouldHaveValidationErrorFor(i => i.Ano);
    }
}
