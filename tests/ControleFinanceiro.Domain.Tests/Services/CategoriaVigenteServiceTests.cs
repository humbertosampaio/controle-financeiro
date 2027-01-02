using AutoFixture;
using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Beneficiarios;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class CategoriaVigenteServiceTests
{
    [Theory, DespesaBeneficiarioAutoData]
    public void ObterDaDespesa_Quando_DespesaEBeneficiarioTemCategoria_Deve_SerADaDespesa(
        Beneficiario beneficiario,
        DespesaAdiada despesa,
        CategoriaDespesa categoriaBeneficiario,
        CategoriaDespesa categoriaDespesa)
    {
        AlteracaoCategoriaBeneficiarioService.Alterar(beneficiario, categoriaBeneficiario);
        AlteracaoCategoriaDespesaService.Alterar(despesa, categoriaDespesa).Should().Succeed();

        IdCategoriaDespesa? idCategoria = CategoriaVigenteService.ObterDaDespesa(despesa, beneficiario.MontarBeneficiariosUsuario());

        idCategoria.Should().Be(categoriaDespesa.Id);
    }

    [Theory, DespesaBeneficiarioAutoData]
    public void ObterDaDespesa_Quando_DespesaSemCategoria_Deve_SerADoBeneficiarioDela(
        Beneficiario beneficiario,
        DespesaAdiada despesa,
        CategoriaDespesa categoriaBeneficiario,
        CategoriaDespesa categoriaOutroBeneficiario,
        TextoObrigatorio nomeOutroBeneficiario)
    {
        Beneficiario outroBeneficiario = beneficiario
            .MontarBeneficiariosUsuario()
            .Resolver([new BeneficiarioNovo(nomeOutroBeneficiario, alias: null)])
            .Value
            .Single();
        AlteracaoCategoriaBeneficiarioService.Alterar(beneficiario, categoriaBeneficiario);
        AlteracaoCategoriaBeneficiarioService.Alterar(outroBeneficiario, categoriaOutroBeneficiario);

        IdCategoriaDespesa? idCategoria = CategoriaVigenteService.ObterDaDespesa(
            despesa,
            outroBeneficiario.MontarBeneficiariosUsuario(beneficiario));

        idCategoria.Should().Be(categoriaBeneficiario.Id);
        despesa.IdCategoria.Should().BeNull();
    }

    [Theory, DespesaBeneficiarioAutoData]
    public void ObterDaDespesa_Quando_NenhumTemCategoria_Deve_SerNula(Beneficiario beneficiario, DespesaAdiada despesa)
    {
        IdCategoriaDespesa? idCategoria = CategoriaVigenteService.ObterDaDespesa(despesa, beneficiario.MontarBeneficiariosUsuario());

        idCategoria.Should().BeNull();
    }

    [Theory, CreditoAutoData]
    public void ObterDaDespesa_Quando_DespesaDeRecorrente_Deve_SerADaRecorrente(
        [Frozen] Beneficiario beneficiario,
        CategoriaDespesa categoriaBeneficiario,
        [Frozen] CategoriaDespesa categoriaRecorrente,
        CenarioLigacaoRecorrente cenario)
    {
        AlteracaoCategoriaBeneficiarioService.Alterar(beneficiario, categoriaBeneficiario);
        DespesaAdiada despesa = cenario.ComprarELigar();

        IdCategoriaDespesa? idCategoria = CategoriaVigenteService.ObterDaDespesa(despesa, beneficiario.MontarBeneficiariosUsuario());

        idCategoria.Should().Be(categoriaRecorrente.Id);
    }

    [Theory, DomainAutoData]
    public void ObterDaDespesa_Quando_BeneficiariosDeOutroUsuario_Deve_LancarExcecao(
        DespesaAdiada despesa,
        Beneficiario beneficiarioOutroUsuario)
    {
        Action act = () => CategoriaVigenteService.ObterDaDespesa(despesa, beneficiarioOutroUsuario.MontarBeneficiariosUsuario());

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("beneficiarios");
    }

    /// <summary>A despesa e as categorias são do usuário do beneficiário, e a despesa foi paga a ele.</summary>
    private sealed class DespesaBeneficiarioAutoDataAttribute : DomainAutoDataAttribute
    {
        public DespesaBeneficiarioAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Freeze<IdUsuario>();
                fixture.Inject(fixture.Freeze<Beneficiario>().Id);
            })
        {
        }
    }
}
