using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class AlteracaoCategoriaBeneficiarioServiceTests
{
    [Theory, DomainAutoData]
    public void Alterar_Quando_SemCategoria_Deve_Definir(
        [Frozen] IdUsuario idUsuario,
        Beneficiario beneficiario,
        CategoriaDespesa categoria)
    {
        beneficiario.IdUsuario.Should().Be(idUsuario);
        beneficiario.IdCategoria.Should().BeNull();

        AlteracaoCategoriaBeneficiarioService.Alterar(beneficiario, categoria);

        beneficiario.IdCategoria.Should().Be(categoria.Id);
    }

    [Theory, DomainAutoData]
    public void Alterar_Quando_JaTemCategoria_Deve_Trocar(
        [Frozen] IdUsuario idUsuario,
        Beneficiario beneficiario,
        CategoriaDespesa categoriaAnterior,
        CategoriaDespesa categoriaNova)
    {
        beneficiario.IdUsuario.Should().Be(idUsuario);
        AlteracaoCategoriaBeneficiarioService.Alterar(beneficiario, categoriaAnterior);

        AlteracaoCategoriaBeneficiarioService.Alterar(beneficiario, categoriaNova);

        beneficiario.IdCategoria.Should().Be(categoriaNova.Id);
    }

    [Theory, DomainAutoData]
    public void Alterar_Quando_CategoriaDeOutroUsuario_Deve_LancarExcecaoSemAlterar(
        Beneficiario beneficiario,
        CategoriaDespesa categoriaOutroUsuario)
    {
        Action act = () => AlteracaoCategoriaBeneficiarioService.Alterar(beneficiario, categoriaOutroUsuario);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("categoria");
        beneficiario.IdCategoria.Should().BeNull();
    }
}
