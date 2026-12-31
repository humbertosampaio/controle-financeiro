using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Shared.ValueObjects;

public sealed class ReaisNaoNegativoTests
{
    [Theory]
    [InlineDomainAutoData]
    [InlineData(0)]
    public void Criar_Quando_ValorMaiorOuIgualAZero_Deve_RetornarSucesso(decimal valor)
    {
        Result<ReaisNaoNegativo> result = ReaisNaoNegativo.Criar(valor);

        result.Should().Succeed()
            .And.Subject.Value.AsDecimal().Should().Be(valor);
    }

    [Fact]
    public void Criar_Quando_NegativoQueArredondaParaZero_Deve_RetornarZero()
    {
        Result<ReaisNaoNegativo> result = ReaisNaoNegativo.Criar(-0.004m);

        result.Should().Succeed().Which.Value.Should().Be(0m);
    }

    [Fact]
    public void Zero_Deve_SerOValorZero()
    {
        ReaisNaoNegativo.Zero.Should().Be((ReaisNaoNegativo)0m);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ValorMenorQueZero_Deve_RetornarFalha(decimal valor)
    {
        valor = -valor;

        Result<ReaisNaoNegativo> result = ReaisNaoNegativo.Criar(valor);

        result.Should().FailWith($"O valor não pode ser negativo. Encontrado: {valor}");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ParametroReais_Deve_RetornarInstanciaEquivalenteADecimal(Reais reais)
    {
        decimal valorDecimal = reais;

        Result<ReaisNaoNegativo> resultReais = ReaisNaoNegativo.Criar(reais);
        Result<ReaisNaoNegativo> resultDecimal = ReaisNaoNegativo.Criar(valorDecimal);

        resultReais.Should().Succeed();
        resultDecimal.Should().Succeed();
        resultReais.Value.Should().Be(resultDecimal.Value);
    }

    [Theory, DomainAutoData]
    public void OperadorExplicitoDecimalParaReaisNaoNegativo_Quando_ValorValido_Deve_RetornarInstancia(decimal valor)
    {
        ReaisNaoNegativo result = (ReaisNaoNegativo)valor;

        result.AsDecimal().Should().Be(valor);
    }

    [Theory, DomainAutoData]
    public void OperadorExplicitoDecimalParaReaisNaoNegativo_Quando_ValorInvalido_Deve_LancarExcecao(decimal valor)
    {
        Func<ReaisNaoNegativo> result = () => (ReaisNaoNegativo)(-valor);

        result.Should().ThrowExactly<ResultFailureException>();
    }
}

internal static class ReaisNaoNegativoExtensions
{
    extension(ReaisNaoNegativo reaisNaoNegativo)
    {
        public decimal AsDecimal() => reaisNaoNegativo;
    }
}