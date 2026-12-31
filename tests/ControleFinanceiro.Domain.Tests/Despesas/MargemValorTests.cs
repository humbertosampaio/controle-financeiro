using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Despesas;

public sealed class MargemValorTests
{
    public static readonly TheoryData<decimal> PorcentagensValidas = new(0m, 0.01m, 12.5m, 99.99m, 100m);

    public static readonly TheoryData<decimal, string> PorcentagensInvalidas = new()
    {
        { -0.01m, "-0,01" },
        { 100.01m, "100,01" },
        { 20.001m, "20,001" },
    };

    public static readonly TheoryData<decimal> ValoresDentroDe20PorCentoDe100 = new(80m, 100m, 120m);
    public static readonly TheoryData<decimal> ValoresForaDe20PorCentoDe100 = new(79.99m, 120.01m);

    [Theory]
    [MemberData(nameof(PorcentagensValidas))]
    public void Criar_Quando_Entre0E100ComAteDuasCasas_Deve_RetornarSucesso(decimal porcentagem)
    {
        Result<MargemValor> result = MargemValor.Criar(porcentagem);

        result.Should().Succeed().Which.Value.Should().Be(porcentagem);
    }

    [Theory]
    [MemberData(nameof(PorcentagensInvalidas))]
    public void Criar_Quando_ForaDaFaixaOuComMaisDeDuasCasas_Deve_RetornarFalha(decimal porcentagem, string textoFornecido)
    {
        Result<MargemValor> result = MargemValor.Criar(porcentagem);

        result.Should().FailWith(
            $"A margem de valor deve ser uma porcentagem entre 0 e 100, com até 2 casas decimais. Valor fornecido: {textoFornecido}");
    }

    [Theory]
    [MemberData(nameof(ValoresDentroDe20PorCentoDe100))]
    public void Aceita_Quando_DentroDaMargem_Deve_SerVerdadeiro(decimal valor)
    {
        MargemValor sut = (MargemValor)20m;

        sut.Aceita(referencia: (ReaisNaoNegativo)100m, (ReaisNaoNegativo)valor).Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(ValoresForaDe20PorCentoDe100))]
    public void Aceita_Quando_ForaDaMargem_Deve_SerFalso(decimal valor)
    {
        MargemValor sut = (MargemValor)20m;

        sut.Aceita(referencia: (ReaisNaoNegativo)100m, (ReaisNaoNegativo)valor).Should().BeFalse();
    }

    /// <remarks>10% de 0,99 é 0,099: arredondado para centavos, o limite seria 1,09, e a compra de 1,09 passaria.</remarks>
    [Fact]
    public void Aceita_Quando_LimiteTemFracaoDeCentavo_Deve_NaoArredondarOLimite()
    {
        MargemValor sut = (MargemValor)10m;

        sut.Aceita(referencia: (ReaisNaoNegativo)0.99m, (ReaisNaoNegativo)1.09m).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void Aceita_Quando_MargemZeroEValorIgual_Deve_SerVerdadeiro(ReaisNaoNegativo valor)
    {
        MargemValor sut = (MargemValor)0m;

        sut.Aceita(referencia: valor, valor).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void Aceita_Quando_MargemZeroEUmCentavoDeDiferenca_Deve_SerFalso(ReaisNaoNegativo referencia)
    {
        MargemValor sut = (MargemValor)0m;
        ReaisNaoNegativo umCentavoAMais = (ReaisNaoNegativo)(referencia.Value + 0.01m);

        sut.Aceita(referencia, umCentavoAMais).Should().BeFalse();
    }
}
