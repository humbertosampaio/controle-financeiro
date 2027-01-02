using AutoFixture;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Sugestoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Sugestoes;

public sealed class SugestaoVinculoTests
{
    [Theory, DomainAutoData]
    public void Criar_Quando_SemAlternativas_Deve_NaoPossuirAlternativas(SugestaoVinculo modelo) =>
        Criar(modelo).Should().Succeed().Which.PossuiAlternativas.Should().BeFalse();

    [Theory, DomainAutoData]
    public void Criar_Quando_NoMaximoDeAlternativas_Deve_MantelasNaOrdem(SugestaoVinculo modelo, IdDespesa primeiraAlternativa, IdDespesa segundaAlternativa)
    {
        SugestaoVinculo sugestao = Criar(modelo, primeiraAlternativa, segundaAlternativa).Should().Succeed().Subject;

        sugestao.Alternativas.Should().Equal(primeiraAlternativa, segundaAlternativa);
        sugestao.PossuiAlternativas.Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_AlternativasAcimaDoMaximo_Deve_Falhar(
        SugestaoVinculo modelo,
        IdDespesa primeiraAlternativa,
        IdDespesa segundaAlternativa,
        IdDespesa terceiraAlternativa)
    {
        Criar(modelo, primeiraAlternativa, segundaAlternativa, terceiraAlternativa).Should().FailWith("A sugestão aceita até 2 alternativas.");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_AlternativasIguais_Deve_Falhar(SugestaoVinculo modelo, IdDespesa alternativa) =>
        Criar(modelo, alternativa, alternativa).Should().FailWith("A alternativa repete outra despesa da sugestão.");

    [Theory, DomainAutoData]
    public void Criar_Quando_AlternativaIgualADespesaSugerida_Deve_Falhar(SugestaoVinculo modelo) =>
        Criar(modelo, modelo.IdDespesa).Should().FailWith("A alternativa repete outra despesa da sugestão.");

    [Theory, DomainAutoData]
    public void Equals_Quando_MesmosCampos_Deve_SerIgual(SugestaoVinculo modelo, IdDespesa alternativa) =>
        modelo.ComAlternativas(alternativa).Should().Be(modelo.ComAlternativas(alternativa));

    [Theory, DomainAutoData]
    public void Equals_Quando_OutrosCriterios_Deve_SerDiferente(SugestaoVinculo modelo)
    {
        CriteriosSugestao apenasValor = CriteriosSugestao.Criar([CriterioSugestao.Valor]).Value;
        CriteriosSugestao apenasData = CriteriosSugestao.Criar([CriterioSugestao.Data]).Value;

        CriarComCriterios(modelo, apenasData).Should().NotBe(CriarComCriterios(modelo, apenasValor));
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_OutraAlternativa_Deve_SerDiferente(SugestaoVinculo modelo, IdDespesa alternativa, IdDespesa outraAlternativa) =>
        modelo.ComAlternativas(alternativa).Should().NotBe(modelo.ComAlternativas(outraAlternativa));

    [Theory, DomainAutoData]
    public void PermiteVinculoAutomatico_Quando_ConfiancaNoLimiar_Deve_SerVerdadeiro(SugestaoVinculo sugestao) =>
        sugestao.PermiteVinculoAutomatico(sugestao.Confianca).Should().BeTrue();

    [Theory, DomainAutoData]
    public void PermiteVinculoAutomatico_Quando_ConfiancaAcimaDoLimiar_Deve_SerVerdadeiro(Fixture fixture)
    {
        fixture.Inject(NivelConfianca.Alta);
        SugestaoVinculo sugestao = fixture.Create<SugestaoVinculo>();

        sugestao.PermiteVinculoAutomatico(NivelConfianca.Media).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void PermiteVinculoAutomatico_Quando_ConfiancaAbaixoDoLimiar_Deve_SerFalso(Fixture fixture)
    {
        fixture.Inject(NivelConfianca.Media);
        SugestaoVinculo sugestao = fixture.Create<SugestaoVinculo>();

        sugestao.PermiteVinculoAutomatico(NivelConfianca.Alta).Should().BeFalse();
    }

    /// <summary>A confiança atinge o limiar, mas a alternativa diz que a sugestão é ambígua.</summary>
    [Theory, DomainAutoData]
    public void PermiteVinculoAutomatico_Quando_PossuiAlternativas_Deve_SerFalso(SugestaoVinculo modelo, IdDespesa alternativa) =>
        modelo.ComAlternativas(alternativa).PermiteVinculoAutomatico(modelo.Confianca).Should().BeFalse();

    private static Result<SugestaoVinculo> Criar(SugestaoVinculo modelo, params IdDespesa[] alternativas) =>
        SugestaoVinculo.Criar(modelo.IdTransacao, modelo.IdDespesa, modelo.Confianca, modelo.Criterios, modelo.Motivo, alternativas);

    private static SugestaoVinculo CriarComCriterios(SugestaoVinculo modelo, CriteriosSugestao criterios) =>
        SugestaoVinculo.Criar(modelo.IdTransacao, modelo.IdDespesa, modelo.Confianca, criterios, modelo.Motivo, alternativas: []).Value;
}
