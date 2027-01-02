using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Alterar;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Empresas.Alterar;

/// <summary>Testes de unidade, sem API nem banco: a regra que o validator acrescenta à dos value objects.</summary>
public sealed class AlterarEmpresaValidatorTests
{
    private readonly AlterarEmpresaValidator _sut = new();

    [Theory, ApiAutoData]
    public void Validate_Quando_AliasesNulo_Deve_RetornarErroNosAliases(AlterarEmpresaRequest requisicao)
    {
        TestValidationResult<AlterarEmpresaRequest> resultado = _sut.TestValidate(requisicao with { Aliases = null! });

        resultado.ShouldHaveValidationErrorFor(r => r.Aliases);
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_SemAliases_Deve_RetornarErroNosAliases(AlterarEmpresaRequest requisicao)
    {
        TestValidationResult<AlterarEmpresaRequest> resultado = _sut.TestValidate(requisicao with { Aliases = [] });

        resultado.ShouldHaveValidationErrorFor(r => r.Aliases);
    }
}
