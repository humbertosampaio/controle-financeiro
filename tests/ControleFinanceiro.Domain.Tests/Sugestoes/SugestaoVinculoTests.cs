using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Sugestoes;

public sealed class SugestaoVinculoTests
{
    [Theory, DomainAutoData]
    public void Criar_Quando_ComCriterio_Deve_GuardarOsCampos(SugestaoVinculo modelo, CriterioSugestao criterio)
    {
        Result<SugestaoVinculo> result = SugestaoVinculo.Criar(modelo.IdTransacao, modelo.IdDespesa, modelo.Confianca, [criterio], modelo.Motivo);

        SugestaoVinculo sugestao = result.Should().Succeed().Subject;
        sugestao.IdTransacao.Should().Be(modelo.IdTransacao);
        sugestao.IdDespesa.Should().Be(modelo.IdDespesa);
        sugestao.Confianca.Should().Be(modelo.Confianca);
        sugestao.Criterios.Should().Equal(criterio);
        sugestao.Motivo.Should().Be(modelo.Motivo);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_CriterioRepetido_Deve_GuardarUmaVez(SugestaoVinculo modelo, CriterioSugestao criterio)
    {
        Result<SugestaoVinculo> result =
            SugestaoVinculo.Criar(modelo.IdTransacao, modelo.IdDespesa, modelo.Confianca, [criterio, criterio], modelo.Motivo);

        result.Should().Succeed().Which.Criterios.Should().Equal(criterio);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SemCriterio_Deve_RetornarFalha(SugestaoVinculo modelo)
    {
        Result<SugestaoVinculo> result = SugestaoVinculo.Criar(modelo.IdTransacao, modelo.IdDespesa, modelo.Confianca, criterios: [], modelo.Motivo);

        result.Should().FailWith("A sugestão precisa de ao menos um critério.");
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_CriteriosEmOutraOrdem_Deve_SerIgual(SugestaoVinculo modelo)
    {
        SugestaoVinculo sugestao = ComCriterios(modelo, CriterioSugestao.Beneficiario, CriterioSugestao.Valor);

        ComCriterios(modelo, CriterioSugestao.Valor, CriterioSugestao.Beneficiario).Should().Be(sugestao);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_CriterioAMais_Deve_SerDiferente(SugestaoVinculo modelo)
    {
        SugestaoVinculo sugestao = ComCriterios(modelo, CriterioSugestao.Beneficiario);

        ComCriterios(modelo, CriterioSugestao.Beneficiario, CriterioSugestao.Valor).Should().NotBe(sugestao);
    }

    private static SugestaoVinculo ComCriterios(SugestaoVinculo modelo, params CriterioSugestao[] criterios) =>
        SugestaoVinculo.Criar(modelo.IdTransacao, modelo.IdDespesa, modelo.Confianca, criterios, modelo.Motivo).Value;
}
