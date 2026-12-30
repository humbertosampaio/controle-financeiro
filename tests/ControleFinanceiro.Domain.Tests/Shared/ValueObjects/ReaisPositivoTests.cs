using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Shared.ValueObjects;

public sealed class ReaisPositivoTests
{
    /// <summary>O menor valor aceito, um centavo, e o que o arredondamento leva a ele.</summary>
    public static TheoryData<decimal> MenoresValoresAceitos => new(0.01m, 0.005m);

    /// <summary>O zero, o que o arredondamento para centavos leva a zero e o negativo.</summary>
    public static TheoryData<decimal> ValoresNaoPositivos => new(0m, 0.004m, -0.01m);

    [Theory, MemberData(nameof(MenoresValoresAceitos))]
    public void Criar_Quando_MenorValorAceito_Deve_GuardarUmCentavo(decimal valor)
    {
        Result<ReaisPositivo> result = ReaisPositivo.Criar(valor);

        result.Should().Succeed().Which.Value.Should().Be(0.01m);
    }

    [Theory, MemberData(nameof(ValoresNaoPositivos))]
    public void Criar_Quando_NaoMaiorQueZero_Deve_RetornarFalha(decimal valor)
    {
        Result<ReaisPositivo> result = ReaisPositivo.Criar(valor);

        result.Should().Fail();
        result.Error.Should().StartWith("O valor deve ser maior que zero.");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ParametroReais_Deve_GuardarOMesmoValor(Reais reais)
    {
        Result<ReaisPositivo> result = ReaisPositivo.Criar(reais);

        result.Should().Succeed().Which.Should().Be((ReaisPositivo)reais.Value);
    }

    [Fact]
    public void OperadorExplicitoDecimalParaReaisPositivo_Quando_Zero_Deve_LancarExcecao()
    {
        Func<ReaisPositivo> result = () => (ReaisPositivo)0m;

        result.Should().ThrowExactly<ResultFailureException>();
    }

    [Theory, DomainAutoData]
    public void ConversaoParaReaisNaoNegativo_Deve_ManterOValor(ReaisPositivo reaisPositivo)
    {
        ReaisNaoNegativo reaisNaoNegativo = reaisPositivo;

        reaisNaoNegativo.Should().Be((ReaisNaoNegativo)reaisPositivo.Value);
    }
}
