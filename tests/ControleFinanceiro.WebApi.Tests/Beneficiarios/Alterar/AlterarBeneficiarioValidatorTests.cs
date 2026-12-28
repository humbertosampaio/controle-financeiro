using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.Alterar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Beneficiarios.Alterar;

public sealed class AlterarBeneficiarioValidatorTests
{
    private readonly AlterarBeneficiarioValidator _sut = new();

    [Theory, ApiAutoData]
    public void Validate_Quando_SemNome_Deve_RetornarErroNoNome(AlterarBeneficiarioRequest requisicao)
    {
        TestValidationResult<AlterarBeneficiarioRequest> resultado = _sut.TestValidate(
            requisicao with { Nome = string.Empty });

        resultado.ShouldHaveValidationErrorFor(r => r.Nome);
    }
}
