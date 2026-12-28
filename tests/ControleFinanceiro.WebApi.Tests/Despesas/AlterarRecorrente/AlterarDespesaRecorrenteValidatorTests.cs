using ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Despesas.AlterarRecorrente;

public sealed class AlterarDespesaRecorrenteValidatorTests
{
    private readonly AlterarDespesaRecorrenteValidator _sut = new();

    [Theory, ApiAutoData]
    public void Validate_Quando_SemMargem_Deve_RetornarErroNaMargem(AlterarDespesaRecorrenteRequest requisicao)
    {
        TestValidationResult<AlterarDespesaRecorrenteRequest> resultado = _sut.TestValidate(
            requisicao with { MargemValor = null });

        resultado.ShouldHaveValidationErrorFor(r => r.MargemValor);
    }
}
