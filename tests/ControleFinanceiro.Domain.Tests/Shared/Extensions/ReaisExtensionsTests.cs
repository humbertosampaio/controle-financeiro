using ControleFinanceiro.Domain.Shared.Extensions;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Tests.Shared.Extensions;

public sealed class ReaisExtensionsTests
{
    [Fact]
    public void Sum_Quando_SequenciaVazia_Deve_RetornarZero()
    {
        ReaisNaoNegativo[] valores = [];

        ReaisNaoNegativo result = valores.Sum(valor => valor);

        result.Should().Be(ReaisNaoNegativo.Zero);
    }

    // Os valores são o assunto: a soma é calculada à mão.
    [Fact]
    public void Sum_Deve_SomarOsValoresSelecionados()
    {
        ReaisNaoNegativo[] valores = [(ReaisNaoNegativo)10.25m, (ReaisNaoNegativo)0.75m, (ReaisNaoNegativo)89m];

        ReaisNaoNegativo result = valores.Sum(valor => valor);

        result.Should().Be((ReaisNaoNegativo)100m);
    }

    // Os valores são o assunto: a soma com sinal é calculada à mão.
    [Fact]
    public void Sum_Quando_ValoresComSinal_Deve_SomarSemPerderOSinal()
    {
        Reais[] valores = [-100.50m, 20.25m, -0.75m];

        Reais result = valores.Sum(valor => valor);

        result.Should().Be((Reais)(-81m));
    }

    [Fact]
    public void Mediana_Quando_QuantidadeImpar_Deve_SerOValorDoMeio()
    {
        ReaisNaoNegativo[] valores = [(ReaisNaoNegativo)300m, (ReaisNaoNegativo)10m, (ReaisNaoNegativo)20m];

        valores.Mediana().Should().Be((ReaisNaoNegativo)20m);
    }

    // A média dos dois do meio é 20,125: o meio centavo sobe.
    [Fact]
    public void Mediana_Quando_QuantidadePar_Deve_SerAMediaDosDoisDoMeioEmCentavos()
    {
        ReaisNaoNegativo[] valores =
            [(ReaisNaoNegativo)300m, (ReaisNaoNegativo)20.25m, (ReaisNaoNegativo)20m, (ReaisNaoNegativo)1m];

        valores.Mediana().Should().Be((ReaisNaoNegativo)20.13m);
    }

    [Fact]
    public void Mediana_Quando_SequenciaVazia_Deve_LancarExcecao()
    {
        ReaisNaoNegativo[] valores = [];

        Action act = () => valores.Mediana();

        act.Should().ThrowExactly<InvalidOperationException>();
    }
}
