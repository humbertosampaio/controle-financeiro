using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.WebApi.Endpoints.Despesas.PagarFatura;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Despesas.PagarFatura;

/// <summary>
/// Testes de unidade, sem API nem banco: as regras que o validator acrescenta ao domínio, os ids vazios. O mês e o ano só
/// delegam às regras compartilhadas; que cada regra está ligada ao campo certo, o teste de integração do endpoint confere.
/// </summary>
public sealed class PagarFaturaValidatorTests
{
    private readonly PagarFaturaValidator _sut = new();

    [Theory, ApiAutoData]
    public void Validate_Quando_RequisicaoValida_Deve_Passar(PagarFaturaRequest requisicao)
    {
        TestValidationResult<PagarFaturaRequest> resultado = _sut.TestValidate(requisicao);

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_IdTransacaoVazio_Deve_RetornarErroNaTransacao(PagarFaturaRequest requisicao)
    {
        TestValidationResult<PagarFaturaRequest> resultado = _sut.TestValidate(requisicao with { IdTransacao = Guid.Empty });

        resultado.ShouldHaveValidationErrorFor(r => r.IdTransacao);
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_IdCartaoVazio_Deve_RetornarErroNoCartao(PagarFaturaRequest requisicao)
    {
        TestValidationResult<PagarFaturaRequest> resultado = _sut.TestValidate(requisicao with { IdCartao = Guid.Empty });

        resultado.ShouldHaveValidationErrorFor(r => r.IdCartao);
    }
}
