using AutoFixture;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Sugestoes;

public sealed class SugestaoVinculoTests
{
    [Theory, DomainAutoData]
    public void Equals_Quando_MesmosCampos_Deve_SerIgual(SugestaoVinculo sugestao) =>
        new SugestaoVinculo(sugestao.IdTransacao, sugestao.IdDespesa, sugestao.Confianca, sugestao.Criterios, sugestao.Motivo).Should().Be(sugestao);

    [Theory, DomainAutoData]
    public void Equals_Quando_OutrosCriterios_Deve_SerDiferente(SugestaoVinculo modelo)
    {
        CriteriosSugestao apenasValor = CriteriosSugestao.Criar([CriterioSugestao.Valor]).Value;
        CriteriosSugestao apenasData = CriteriosSugestao.Criar([CriterioSugestao.Data]).Value;
        SugestaoVinculo sugestao = new(modelo.IdTransacao, modelo.IdDespesa, modelo.Confianca, apenasValor, modelo.Motivo);

        new SugestaoVinculo(modelo.IdTransacao, modelo.IdDespesa, modelo.Confianca, apenasData, modelo.Motivo).Should().NotBe(sugestao);
    }

    [Theory, DomainAutoData]
    public void Atinge_Quando_ConfiancaNoLimiar_Deve_SerVerdadeiro(SugestaoVinculo sugestao) =>
        sugestao.Atinge(sugestao.Confianca).Should().BeTrue();

    [Theory, DomainAutoData]
    public void Atinge_Quando_ConfiancaAcimaDoLimiar_Deve_SerVerdadeiro(Fixture fixture)
    {
        fixture.Inject(NivelConfianca.Alta);
        SugestaoVinculo sugestao = fixture.Create<SugestaoVinculo>();

        sugestao.Atinge(NivelConfianca.Media).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void Atinge_Quando_ConfiancaAbaixoDoLimiar_Deve_SerFalso(Fixture fixture)
    {
        fixture.Inject(NivelConfianca.Media);
        SugestaoVinculo sugestao = fixture.Create<SugestaoVinculo>();

        sugestao.Atinge(NivelConfianca.Alta).Should().BeFalse();
    }
}
