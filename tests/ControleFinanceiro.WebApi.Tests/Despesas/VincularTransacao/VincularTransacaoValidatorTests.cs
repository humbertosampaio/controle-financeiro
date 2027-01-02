using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.WebApi.Endpoints.Despesas.VincularTransacao;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;

public sealed class VincularTransacaoValidatorTests
{
    private readonly VincularTransacaoValidator _sut = new();

    [Theory, ApiAutoData]
    public void Validate_Quando_MesDespesaNulo_Deve_RetornarErroNoMesDespesa(VincularTransacaoRequest requisicao)
    {
        TestValidationResult<VincularTransacaoRequest> resultado = _sut.TestValidate(requisicao with { MesDespesa = null! });

        resultado.ShouldHaveValidationErrorFor(r => r.MesDespesa);
    }
}
