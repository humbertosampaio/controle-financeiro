using ControleFinanceiro.WebApi.Endpoints.Usuarios.AlterarPapelCartao;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Usuarios.AlterarPapelCartao;

/// <summary>
/// Testes de unidade, sem API nem banco: as regras que o validator acrescenta ao domínio. Que cada regra está ligada ao
/// campo certo, o teste de integração do endpoint confere.
/// </summary>
public sealed class AlterarPapelCartaoValidatorTests
{
    private readonly AlterarPapelCartaoValidator _sut = new();

    [Theory, ApiAutoData]
    public void Validate_Quando_RequisicaoValida_Deve_Passar(
        Guid idUsuario,
        Guid idCartao,
        AlterarPapelCartaoRequest requisicao)
    {
        TestValidationResult<AlterarPapelCartaoRequest> resultado =
            _sut.TestValidate(requisicao with { IdUsuario = idUsuario, IdCartao = idCartao });

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineApiAutoData(-1)]
    [InlineApiAutoData(5)]
    public void Validate_Quando_PapelDesconhecido_Deve_RetornarErroNoPapel(int papel, AlterarPapelCartaoRequest requisicao)
    {
        TestValidationResult<AlterarPapelCartaoRequest> resultado = _sut.TestValidate(requisicao with { Papel = papel });

        resultado.ShouldHaveValidationErrorFor(r => r.Papel);
    }
}
