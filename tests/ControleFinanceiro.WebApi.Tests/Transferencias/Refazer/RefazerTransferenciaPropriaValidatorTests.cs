using AutoFixture.Xunit2;
using ControleFinanceiro.WebApi.Endpoints.Transferencias.Refazer;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Transferencias.Refazer;

/// <summary>Testes de unidade, sem API nem banco: a regra que o validator acrescenta ao domínio, o id vazio.</summary>
public sealed class RefazerTransferenciaPropriaValidatorTests
{
    private readonly RefazerTransferenciaPropriaValidator _sut = new();

    [Theory, AutoData]
    public void Validate_Quando_RequisicaoValida_Deve_Passar(RefazerTransferenciaPropriaRequest requisicao)
    {
        TestValidationResult<RefazerTransferenciaPropriaRequest> resultado = _sut.TestValidate(requisicao);

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory, AutoData]
    public void Validate_Quando_IdTransferenciaPropriaVazio_Deve_RetornarErroNaTransferenciaPropria(RefazerTransferenciaPropriaRequest requisicao)
    {
        TestValidationResult<RefazerTransferenciaPropriaRequest> resultado = _sut.TestValidate(requisicao with { IdTransferenciaPropria = Guid.Empty });

        resultado.ShouldHaveValidationErrorFor(r => r.IdTransferenciaPropria);
    }
}
