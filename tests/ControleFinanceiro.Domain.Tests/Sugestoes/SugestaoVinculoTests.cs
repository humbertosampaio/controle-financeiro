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
}
