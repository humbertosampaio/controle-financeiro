using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Shared.ValueObjects;

public sealed class ReaisTests
{
    // Literais decimal, e não double no InlineData: desde o .NET 11 a conversão de double para decimal é
    // exata, e 15.345 chegaria como 15,34500000000000063...
    public static readonly TheoryData<decimal, decimal> ValoresComMaisDeDuasCasas = new()
    {
        { 15.344m, 15.34m },
        { 15.345m, 15.35m },
        { -15.345m, -15.35m },
        { 15.3m, 15.30m },
    };

    public static readonly TheoryData<decimal> ZerosNegativos = new(0.00m, 0.004m);

    public static readonly TheoryData<decimal, string> ValoresFormatados = new()
    {
        { 0m, "R$ 0,00" },
        { 10m, "R$ 10,00" },
        { 15.3m, "R$ 15,30" },
        { 15.344m, "R$ 15,34" },
        { 15.345m, "R$ 15,35" },
        { 15.346m, "R$ 15,35" },
    };

    [Theory, DomainAutoData]
    public void Construtor_Quando_ValorDecimal_Deve_ExporValor(decimal valor)
    {
        Reais sut = new(valor);

        sut.Value.Should().Be(valor);
    }

    [Theory]
    [MemberData(nameof(ValoresComMaisDeDuasCasas))]
    public void Construtor_Quando_MaisDeDuasCasasDecimais_Deve_ArredondarParaCentavos(decimal valor, decimal esperado)
    {
        Reais sut = new(valor);

        sut.Value.Should().Be(esperado);
    }

    [Theory]
    [MemberData(nameof(ZerosNegativos))]
    public void Construtor_Quando_ZeroNegativo_Deve_GuardarOZeroSemSinal(decimal valor)
    {
        Reais sut = new(-valor);

        sut.Value.Should().Be(0m);
        decimal.IsNegative(sut).Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(ValoresFormatados))]
    public void ToString_Deve_RetornarStringFormatadaComoValorMonetarioComDuasCasasDecimais(decimal valor, string resultadoEsperado)
    {
        Reais sut = new(valor);

        string resultado = sut.ToString();

        resultado.Should().Be(resultadoEsperado);
    }

    [Fact]
    public void ToString_Quando_ValorNegativo_Deve_RetornarStringFormatadaComSinal()
    {
        Reais sut = new(-10);

        string resultado = sut.ToString();

        resultado.Should().Be("-R$ 10,00");
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_MesmoValor_Deve_RetornarTrue([Frozen] decimal valor)
    {
        Reais reais1 = new(valor);
        Reais reais2 = new(valor);

        reais1.Should().Be(reais2);
        (reais1 == reais2).Should().BeTrue();
        reais1.GetHashCode().Should().Be(reais2.GetHashCode());
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_ValoresDiferentes_Deve_RetornarFalse(decimal valor1, decimal valor2)
    {
        Reais reais1 = new(valor1);
        Reais reais2 = new(valor2);

        reais1.Should().NotBe(reais2);
        (reais1 == reais2).Should().BeFalse();
        reais1.GetHashCode().Should().NotBe(reais2.GetHashCode());
    }

    [Theory, DomainAutoData]
    public void OperadorSoma_Quando_DoisValores_Deve_RetornarSoma(decimal valor1, decimal valor2)
    {
        Reais reais1 = new(valor1);
        Reais reais2 = new(valor2);

        Reais resultado = reais1 + reais2;

        resultado.Value.Should().Be(valor1 + valor2);
    }

    [Theory, DomainAutoData]
    public void OperadorSubtracao_Quando_DoisValores_Deve_RetornarDiferenca(decimal valor1, decimal valor2)
    {
        Reais reais1 = new(valor1);
        Reais reais2 = new(valor2);

        Reais resultado = reais1 - reais2;

        resultado.Value.Should().Be(valor1 - valor2);
    }

    [Theory, DomainAutoData]
    public void OperadorImplicitoDecimalParaReais_Deve_RetornarInstanciaEquivalente(decimal valor)
    {
        Reais resultado = valor;

        resultado.Value.Should().Be(valor);
    }

    [Theory, DomainAutoData]
    public void OperadorImplicitoReaisParaDecimal_Deve_RetornarValor(decimal valor)
    {
        Reais reais = new(valor);

        decimal resultado = reais;

        resultado.Should().Be(valor);
    }

    [Theory, DomainAutoData]
    public void Absoluto_Quando_ValorPositivo_Deve_SerOMesmoValor(ReaisNaoNegativo valor)
    {
        Reais reais = valor.Value;

        reais.Absoluto.Should().Be(valor);
    }

    [Theory, DomainAutoData]
    public void Absoluto_Quando_ValorNegativo_Deve_TirarOSinal(ReaisNaoNegativo valor)
    {
        Reais negativo = -valor;

        negativo.Absoluto.Should().Be(valor);
    }

    [Theory, DomainAutoData]
    public void ComoNaoNegativo_Quando_ValorNaoNegativo_Deve_TerOMesmoValor(ReaisNaoNegativo valor)
    {
        Reais reais = valor.Value;

        reais.ComoNaoNegativo().Should().Be(valor);
    }

    [Theory, DomainAutoData]
    public void ComoNaoNegativo_Quando_ValorNegativo_Deve_LancarExcecao(ReaisNaoNegativo valor)
    {
        Reais negativo = (valor.Value + 0.01m) * -1;

        Action act = () => negativo.ComoNaoNegativo();

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }
}
