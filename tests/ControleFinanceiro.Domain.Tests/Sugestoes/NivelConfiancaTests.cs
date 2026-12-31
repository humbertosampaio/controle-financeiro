using ControleFinanceiro.Domain.Sugestoes;

namespace ControleFinanceiro.Domain.Tests.Sugestoes;

public sealed class NivelConfiancaTests
{
    // O atributo exige constante, e o SmartEnum não dá uma.
    private const int Baixa = 0;
    private const int Media = 1;
    private const int Alta = 2;

    [Theory]
    [InlineData(Baixa, Baixa)]
    [InlineData(Media, Media)]
    [InlineData(Alta, Alta)]
    [InlineData(Media, Baixa)]
    [InlineData(Alta, Media)]
    public void Atinge_Quando_IgualOuAcimaDoLimiar_Deve_SerVerdadeiro(int nivel, int limiar)
    {
        NivelConfianca.FromValue(nivel).Atinge(NivelConfianca.FromValue(limiar)).Should().BeTrue();
    }

    [Theory]
    [InlineData(Baixa, Media)]
    [InlineData(Media, Alta)]
    public void Atinge_Quando_AbaixoDoLimiar_Deve_SerFalso(int nivel, int limiar)
    {
        NivelConfianca.FromValue(nivel).Atinge(NivelConfianca.FromValue(limiar)).Should().BeFalse();
    }

    [Theory]
    [InlineData(Media)]
    [InlineData(Alta)]
    public void PermiteVinculoAutomatico_Quando_MediaOuAlta_Deve_SerVerdadeiro(int nivel)
    {
        NivelConfianca.FromValue(nivel).PermiteVinculoAutomatico.Should().BeTrue();
    }

    [Fact]
    public void PermiteVinculoAutomatico_Quando_Baixa_Deve_SerFalso()
    {
        NivelConfianca.Baixa.PermiteVinculoAutomatico.Should().BeFalse();
    }

    [Fact]
    public void LimiaresVinculoAutomatico_Deve_TrazerAMediaEAAltaEmOrdem()
    {
        NivelConfianca.LimiaresVinculoAutomatico.Should().Equal(NivelConfianca.Media, NivelConfianca.Alta);
    }
}
