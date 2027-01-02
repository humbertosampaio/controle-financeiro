using AutoFixture.Xunit2;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.WebApi.Endpoints.Categorias.CadastrarLote;
using FluentValidation.TestHelper;

namespace ControleFinanceiro.WebApi.Tests.Categorias.CadastrarLote;

/// <summary>
/// Testes de unidade, sem API nem banco: as regras que o validator acrescenta ao domínio. Nome e alias só delegam aos
/// value objects, já testados no domínio; que cada regra está ligada ao campo certo, o teste de integração do endpoint
/// confere.
/// </summary>
public sealed class CadastrarLoteCategoriasValidatorTests
{
    private readonly CadastrarLoteCategoriasValidator _sut = new();

    [Theory, ApiAutoData]
    public void Validate_Quando_RequisicaoValida_Deve_Passar(CadastrarLoteCategoriasRequest requisicao)
    {
        TestValidationResult<CadastrarLoteCategoriasRequest> resultado = _sut.TestValidate(requisicao);

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_Quando_SemItens_Deve_RetornarErroNosItens()
    {
        TestValidationResult<CadastrarLoteCategoriasRequest> resultado =
            _sut.TestValidate(new CadastrarLoteCategoriasRequest { Itens = [] });

        resultado.ShouldHaveValidationErrorFor(r => r.Itens);
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_ItensAcimaDoLimite_Deve_RetornarErroNosItens(ItemCategoriaDto item)
    {
        CadastrarLoteCategoriasRequest requisicao = new()
        {
            Itens = Enumerable.Repeat(item, CadastrarLoteCategoriasValidator.TamanhoMaximoLote + 1).ToArray(),
        };

        TestValidationResult<CadastrarLoteCategoriasRequest> resultado = _sut.TestValidate(requisicao);

        resultado.ShouldHaveValidationErrorFor(r => r.Itens);
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_LoteNoLimite_Deve_Passar(ItemCategoriaDto item)
    {
        CadastrarLoteCategoriasRequest requisicao = new()
        {
            Itens = Enumerable.Repeat(item, CadastrarLoteCategoriasValidator.TamanhoMaximoLote).ToArray(),
        };

        TestValidationResult<CadastrarLoteCategoriasRequest> resultado = _sut.TestValidate(requisicao);

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Theory, AutoData]
    public void Validate_Quando_CategoriaExistenteSemAlias_Deve_RetornarErroNoAlias(Guid idCategoria)
    {
        CadastrarLoteCategoriasRequest requisicao = new()
        {
            Itens = [new ItemCategoriaDto { IdCategoria = idCategoria }],
        };

        TestValidationResult<CadastrarLoteCategoriasRequest> resultado = _sut.TestValidate(requisicao);

        resultado.ShouldHaveValidationErrorFor("Itens[0].Alias");
    }

    [Theory, ApiAutoData]
    public void Validate_Quando_CategoriaNovaSemAlias_Deve_Passar(CadastrarLoteCategoriasRequest requisicao)
    {
        CadastrarLoteCategoriasRequest semAlias = requisicao with
        {
            Itens = [requisicao.Itens[0] with { Alias = null }],
        };

        TestValidationResult<CadastrarLoteCategoriasRequest> resultado = _sut.TestValidate(semAlias);

        resultado.ShouldNotHaveAnyValidationErrors();
    }
}
