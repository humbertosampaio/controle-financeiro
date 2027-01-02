using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Usuarios.Cadastrar;

/// <summary>
/// Testes de unidade, sem API nem banco: o teto do dinheiro, que o validator acrescenta ao domínio, em cada campo. O resto
/// delega aos value objects, já testados no domínio.
/// </summary>
public sealed class CadastrarUsuarioValidatorTests
{
    private const decimal ValorAcimaTeto = 1_000_000_000_000m;

    private readonly CadastrarUsuarioValidator _sut = new();

    [Theory, ApiAutoData]
    public void Validate_Quando_RendaBrutaAcimaTeto_Deve_RetornarErroSoNaRenda(CadastrarUsuarioRequest requisicao)
    {
        TestValidationResult<CadastrarUsuarioRequest> resultado = _sut.TestValidate(requisicao with { RendaBruta = ValorAcimaTeto });

        resultado.ShouldHaveValidationErrorFor(r => r.RendaBruta).Only();
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_DescontoAcimaTeto_Deve_RetornarErroSoNoDesconto(
        CadastrarUsuarioRequest requisicao,
        DescontoSalarialDto desconto)
    {
        TestValidationResult<CadastrarUsuarioRequest> resultado = _sut.TestValidate(
            requisicao with { DescontosSalariais = [desconto with { Valor = ValorAcimaTeto }] });

        resultado.ShouldHaveValidationErrorFor("DescontosSalariais[0].Valor").Only();
    }
}
