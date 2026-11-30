using ControleFinanceiro.Agente.Options;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.Agente.Tests.Options;

public sealed class AnthropicOptionsValidatorTests
{
    private readonly AnthropicOptionsValidator _sut = new();

    [Fact]
    public void Validate_Quando_ComApiKey_Deve_Passar()
    {
        TestValidationResult<AnthropicOptions> resultado = _sut.TestValidate(new AnthropicOptions { ApiKey = "chave-de-teste" });

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_Quando_SemApiKey_Deve_RetornarErroNaApiKey(string? apiKey)
    {
        TestValidationResult<AnthropicOptions> resultado = _sut.TestValidate(new AnthropicOptions { ApiKey = apiKey! });

        resultado
            .ShouldHaveValidationErrorFor(o => o.ApiKey)
            .WithErrorMessage("'Api Key' deve ser informado.");
    }
}
