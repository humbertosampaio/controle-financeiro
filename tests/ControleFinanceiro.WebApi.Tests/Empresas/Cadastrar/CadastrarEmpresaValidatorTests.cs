using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Empresas.Cadastrar;

/// <summary>Testes de unidade, sem API nem banco: a regra que o validator acrescenta à dos value objects.</summary>
public sealed class CadastrarEmpresaValidatorTests
{
    private readonly CadastrarEmpresaValidator _sut = new();

    [Theory, ApiAutoData]
    public void Validate_Quando_AliasesNulo_Deve_RetornarErroNosAliases(CadastrarEmpresaRequest requisicao)
    {
        TestValidationResult<CadastrarEmpresaRequest> resultado = _sut.TestValidate(requisicao with { Aliases = null! });

        resultado.ShouldHaveValidationErrorFor(r => r.Aliases);
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_SemAliases_Deve_RetornarErroNosAliases(CadastrarEmpresaRequest requisicao)
    {
        TestValidationResult<CadastrarEmpresaRequest> resultado = _sut.TestValidate(requisicao with { Aliases = [] });

        resultado.ShouldHaveValidationErrorFor(r => r.Aliases);
    }
}
