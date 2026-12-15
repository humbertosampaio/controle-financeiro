using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarConta;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Usuarios.AdicionarConta;

/// <summary>
/// Testes de unidade, sem API nem banco: as regras que o validator acrescenta ao domínio. O sufixo só delega ao value
/// object, já testado no domínio; que cada regra está ligada ao campo certo, o teste de integração do endpoint confere.
/// </summary>
public sealed class AdicionarContaValidatorTests
{
    private readonly AdicionarContaValidator _sut = new();

    [Theory, ApiAutoData]
    public void Validate_Quando_RequisicaoValida_Deve_Passar(Guid idUsuario, AdicionarContaRequest requisicao)
    {
        TestValidationResult<AdicionarContaRequest> resultado = _sut.TestValidate(requisicao with { IdUsuario = idUsuario });

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_IdUsuarioVazio_Deve_RetornarErroNoIdUsuario(AdicionarContaRequest requisicao)
    {
        TestValidationResult<AdicionarContaRequest> resultado = _sut.TestValidate(requisicao with { IdUsuario = Guid.Empty });

        resultado.ShouldHaveValidationErrorFor(r => r.IdUsuario);
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_BancoConhecido_Deve_AceitarOBanco(Banco banco, AdicionarContaRequest requisicao)
    {
        TestValidationResult<AdicionarContaRequest> resultado = _sut.TestValidate(requisicao with { Banco = banco });

        resultado.ShouldNotHaveValidationErrorFor(r => r.Banco);
    }

    [Theory]
    [InlineApiAutoData(null)]
    [InlineApiAutoData("")]
    [InlineApiAutoData("999")]
    public void Validate_Quando_BancoDesconhecido_Deve_RetornarErroNoBanco(string? banco, AdicionarContaRequest requisicao)
    {
        TestValidationResult<AdicionarContaRequest> resultado = _sut.TestValidate(requisicao with { Banco = banco! });

        resultado.ShouldHaveValidationErrorFor(r => r.Banco);
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_TipoConhecido_Deve_AceitarOTipo(TipoConta tipo, AdicionarContaRequest requisicao)
    {
        TestValidationResult<AdicionarContaRequest> resultado = _sut.TestValidate(requisicao with { Tipo = tipo });

        resultado.ShouldNotHaveValidationErrorFor(r => r.Tipo);
    }

    [Theory]
    [InlineApiAutoData(0)]
    [InlineApiAutoData(4)]
    public void Validate_Quando_TipoDesconhecido_Deve_RetornarErroNoTipo(int tipo, AdicionarContaRequest requisicao)
    {
        TestValidationResult<AdicionarContaRequest> resultado = _sut.TestValidate(requisicao with { Tipo = tipo });

        resultado.ShouldHaveValidationErrorFor(r => r.Tipo);
    }
}
