using AutoFixture.Xunit2;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.Alterar;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Beneficiarios.Alterar;

/// <summary>
/// Testes de unidade, sem API nem banco: o nome e a categoria podem vir sozinhos, e um deles é obrigatório. O resto delega
/// ao value object e aos ids, já testados no domínio.
/// </summary>
public sealed class AlterarBeneficiarioValidatorTests
{
    private readonly AlterarBeneficiarioValidator _sut = new();

    [Theory, AutoData]
    public void Validate_Quando_ApenasNome_Deve_Passar(AlterarBeneficiarioRequest requisicao)
    {
        TestValidationResult<AlterarBeneficiarioRequest> resultado = _sut.TestValidate(
            requisicao with { IdCategoria = null });

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory, AutoData]
    public void Validate_Quando_ApenasCategoria_Deve_Passar(AlterarBeneficiarioRequest requisicao)
    {
        TestValidationResult<AlterarBeneficiarioRequest> resultado = _sut.TestValidate(
            requisicao with { Nome = null });

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory, AutoData]
    public void Validate_Quando_NomeVazio_Deve_RetornarErroNoNome(AlterarBeneficiarioRequest requisicao)
    {
        TestValidationResult<AlterarBeneficiarioRequest> resultado = _sut.TestValidate(
            requisicao with { Nome = string.Empty });

        resultado.ShouldHaveValidationErrorFor(r => r.Nome).Only();
    }

    [Theory, AutoData]
    public void Validate_Quando_IdCategoriaVazio_Deve_RetornarErroNaCategoria(AlterarBeneficiarioRequest requisicao)
    {
        TestValidationResult<AlterarBeneficiarioRequest> resultado = _sut.TestValidate(
            requisicao with { IdCategoria = Guid.Empty });

        resultado.ShouldHaveValidationErrorFor(r => r.IdCategoria).Only();
    }

    [Theory, AutoData]
    public void Validate_Quando_SemNenhumCampo_Deve_RetornarErroGeral(AlterarBeneficiarioRequest requisicao)
    {
        TestValidationResult<AlterarBeneficiarioRequest> resultado = _sut.TestValidate(
            requisicao with { Nome = null, IdCategoria = null });

        resultado.ShouldHaveValidationErrorFor("generalErrors").Only();
    }
}
