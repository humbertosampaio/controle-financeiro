using AutoFixture.Xunit2;
using ControleFinanceiro.WebApi.Endpoints.Empresas.RegistrarDevolucaoAporte;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Empresas.RegistrarDevolucaoAporte;

/// <summary>Testes de unidade, sem API nem banco: a regra que o validator acrescenta ao domínio, o id vazio.</summary>
public sealed class RegistrarDevolucaoAporteValidatorTests
{
    private readonly RegistrarDevolucaoAporteValidator _sut = new();

    [Theory, AutoData]
    public void Validate_Quando_RequisicaoValida_Deve_Passar(RegistrarDevolucaoAporteRequest requisicao)
    {
        TestValidationResult<RegistrarDevolucaoAporteRequest> resultado = _sut.TestValidate(requisicao);

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory, AutoData]
    public void Validate_Quando_IdTransacaoVazio_Deve_RetornarErroNaTransacao(RegistrarDevolucaoAporteRequest requisicao)
    {
        TestValidationResult<RegistrarDevolucaoAporteRequest> resultado = _sut.TestValidate(requisicao with { IdTransacao = Guid.Empty });

        resultado.ShouldHaveValidationErrorFor(r => r.IdTransacao);
    }
}
