using AutoFixture.Xunit2;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.DesassociarCategoria;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Beneficiarios.DesassociarCategoria;

/// <summary>Testes de unidade, sem API nem banco: a regra que o validator acrescenta ao domínio, o id vazio.</summary>
public sealed class DesassociarCategoriaBeneficiarioValidatorTests
{
    private readonly DesassociarCategoriaBeneficiarioValidator _sut = new();

    [Theory, AutoData]
    public void Validate_Quando_RequisicaoValida_Deve_Passar(DesassociarCategoriaBeneficiarioRequest requisicao)
    {
        TestValidationResult<DesassociarCategoriaBeneficiarioRequest> resultado = _sut.TestValidate(requisicao);

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_Quando_IdBeneficiarioVazio_Deve_RetornarErroNoBeneficiario()
    {
        TestValidationResult<DesassociarCategoriaBeneficiarioRequest> resultado = _sut.TestValidate(
            new DesassociarCategoriaBeneficiarioRequest { IdBeneficiario = Guid.Empty });

        resultado.ShouldHaveValidationErrorFor(r => r.IdBeneficiario);
    }
}
