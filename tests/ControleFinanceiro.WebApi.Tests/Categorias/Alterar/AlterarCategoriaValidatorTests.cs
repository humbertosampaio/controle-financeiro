using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.WebApi.Endpoints.Categorias.Alterar;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Categorias.Alterar;

public sealed class AlterarCategoriaValidatorTests
{
    private readonly AlterarCategoriaValidator _sut = new();

    [Theory, ApiAutoData]
    public void Validate_Quando_SemNome_Deve_RetornarErroNoNome(AlterarCategoriaRequest requisicao)
    {
        TestValidationResult<AlterarCategoriaRequest> resultado = _sut.TestValidate(
            requisicao with { Nome = string.Empty });

        resultado.ShouldHaveValidationErrorFor(r => r.Nome);
    }
}
