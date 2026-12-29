using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class AlteracaoCategoriaDespesaServiceTests
{
    [Theory, DomainAutoData]
    public void Alterar_Quando_CategoriaDoMesmoUsuario_Deve_TrocarACategoria(
        [Frozen] IdUsuario idUsuario,
        DespesaParcelada despesa,
        CategoriaDespesa categoria)
    {
        despesa.IdUsuario.Should().Be(idUsuario);

        UnitResult<Erro> result = AlteracaoCategoriaDespesaService.Alterar(despesa, categoria);

        result.Should().Succeed();
        despesa.IdCategoria.Should().Be(categoria.Id);
    }

    [Theory, CreditoAutoData]
    public void Alterar_Quando_DespesaComRecorrente_Deve_FalharEManterACategoria(
        CenarioLigacaoRecorrente cenario,
        CategoriaDespesa categoria)
    {
        DespesaAdiada despesa = cenario.ComprarELigar();
        IdCategoriaDespesa? categoriaOriginal = despesa.IdCategoria;

        UnitResult<Erro> result = AlteracaoCategoriaDespesaService.Alterar(despesa, categoria);

        result.Should().FailWith(ErroCategoriaDefinidaRecorrente.Instancia);
        despesa.IdCategoria.Should().Be(categoriaOriginal);
    }

    [Theory, CreditoAutoData]
    public void Alterar_Quando_LigacaoDesfeita_Deve_TrocarACategoria(CenarioLigacaoRecorrente cenario, CategoriaDespesa categoria)
    {
        DespesaAdiada despesa = cenario.ComprarELigar();
        despesa.DesfazerLigacaoRecorrente().Should().Succeed();

        UnitResult<Erro> result = AlteracaoCategoriaDespesaService.Alterar(despesa, categoria);

        result.Should().Succeed();
        despesa.IdCategoria.Should().Be(categoria.Id);
    }

    [Theory, DomainAutoData]
    public void Alterar_Quando_CategoriaDeOutroUsuario_Deve_LancarExcecao(DespesaParcelada despesa, CategoriaDespesa categoria)
    {
        Action act = () => AlteracaoCategoriaDespesaService.Alterar(despesa, categoria);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("categoria");
    }

    [Theory, DomainAutoData]
    public void Alterar_Quando_CategoriaDeOutroUsuario_Deve_ManterACategoriaAtual(DespesaParcelada despesa, CategoriaDespesa categoria)
    {
        IdCategoriaDespesa? categoriaOriginal = despesa.IdCategoria;

        Action act = () => AlteracaoCategoriaDespesaService.Alterar(despesa, categoria);

        act.Should().Throw<ArgumentException>();
        despesa.IdCategoria.Should().Be(categoriaOriginal);
    }
}
