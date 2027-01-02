using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.WebApi.Endpoints.Despesas.Alterar;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Despesas.Alterar;

public sealed class AlterarDespesaValidatorTests
{
    private readonly AlterarDespesaValidator _sut = new();

    [Theory, ApiAutoData]
    public void Validate_Quando_SemCategoria_Deve_RetornarErroNaCategoria(AlterarDespesaRequest requisicao)
    {
        TestValidationResult<AlterarDespesaRequest> resultado = _sut.TestValidate(
            requisicao with { IdCategoria = Guid.Empty });

        resultado.ShouldHaveValidationErrorFor(r => r.IdCategoria);
    }
}
