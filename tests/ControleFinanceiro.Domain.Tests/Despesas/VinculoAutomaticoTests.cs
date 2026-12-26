using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Despesas;

public sealed class VinculoAutomaticoTests
{
    [Theory, DomainAutoData]
    public void Criar_Quando_ConfiancaPermite_Deve_GuardarOsCampos(VinculoAutomatico modelo, CriteriosSugestao criterios)
    {
        Result<VinculoAutomatico> result = VinculoAutomatico.Criar(modelo.IdTransacao, modelo.Confianca, criterios, modelo.RegistradoEm);

        VinculoAutomatico vinculo = result.Should().Succeed().Subject;
        vinculo.IdTransacao.Should().Be(modelo.IdTransacao);
        vinculo.Confianca.Should().Be(modelo.Confianca);
        vinculo.Criterios.Should().Be(criterios);
        vinculo.RegistradoEm.Should().Be(modelo.RegistradoEm);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ConfiancaBaixa_Deve_RetornarFalha(VinculoAutomatico modelo)
    {
        Result<VinculoAutomatico> result =
            VinculoAutomatico.Criar(modelo.IdTransacao, NivelConfianca.Baixa, modelo.Criterios, modelo.RegistradoEm);

        result.Should().FailWith("A confiança não basta para um vínculo automático.");
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_OutraTransacao_Deve_SerDiferente(VinculoAutomatico modelo, IdTransacao outraTransacao) =>
        VinculoAutomatico.Criar(outraTransacao, modelo.Confianca, modelo.Criterios, modelo.RegistradoEm).Value.Should().NotBe(modelo);

    [Theory, DomainAutoData]
    public void Equals_Quando_OutraConfianca_Deve_SerDiferente(VinculoAutomatico modelo)
    {
        NivelConfianca outraConfianca = modelo.Confianca == NivelConfianca.Alta ? NivelConfianca.Media : NivelConfianca.Alta;

        VinculoAutomatico.Criar(modelo.IdTransacao, outraConfianca, modelo.Criterios, modelo.RegistradoEm).Value.Should().NotBe(modelo);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_OutroMomento_Deve_SerDiferente(VinculoAutomatico modelo)
    {
        DateTimeOffset outroMomento = modelo.RegistradoEm.AddSeconds(1);

        VinculoAutomatico.Criar(modelo.IdTransacao, modelo.Confianca, modelo.Criterios, outroMomento).Value.Should().NotBe(modelo);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_OutrosCriterios_Deve_SerDiferente(IdTransacao idTransacao, DateTimeOffset registradoEm)
    {
        CriteriosSugestao apenasValor = CriteriosSugestao.Criar([CriterioSugestao.Valor]).Value;
        CriteriosSugestao apenasData = CriteriosSugestao.Criar([CriterioSugestao.Data]).Value;
        VinculoAutomatico vinculo = VinculoAutomatico.Criar(idTransacao, NivelConfianca.Alta, apenasValor, registradoEm).Value;

        VinculoAutomatico.Criar(idTransacao, NivelConfianca.Alta, apenasData, registradoEm).Value.Should().NotBe(vinculo);
    }
}
