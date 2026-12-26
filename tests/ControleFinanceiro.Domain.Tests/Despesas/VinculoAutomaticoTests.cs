using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Despesas;

public sealed class VinculoAutomaticoTests
{
    [Theory, DomainAutoData]
    public void Criar_Quando_ConfiancaPermiteEComCriterio_Deve_GuardarOsCampos(VinculoAutomatico modelo, CriterioSugestao criterio)
    {
        Result<VinculoAutomatico> result = VinculoAutomatico.Criar(modelo.IdTransacao, modelo.Confianca, [criterio], modelo.RegistradoEm);

        VinculoAutomatico vinculo = result.Should().Succeed().Subject;
        vinculo.IdTransacao.Should().Be(modelo.IdTransacao);
        vinculo.Confianca.Should().Be(modelo.Confianca);
        vinculo.Criterios.Should().Equal(criterio);
        vinculo.RegistradoEm.Should().Be(modelo.RegistradoEm);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_CriterioRepetido_Deve_GuardarUmaVez(VinculoAutomatico modelo, CriterioSugestao criterio)
    {
        Result<VinculoAutomatico> result =
            VinculoAutomatico.Criar(modelo.IdTransacao, modelo.Confianca, [criterio, criterio], modelo.RegistradoEm);

        result.Should().Succeed().Which.Criterios.Should().Equal(criterio);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SemCriterio_Deve_RetornarFalha(VinculoAutomatico modelo)
    {
        Result<VinculoAutomatico> result = VinculoAutomatico.Criar(modelo.IdTransacao, modelo.Confianca, criterios: [], modelo.RegistradoEm);

        result.Should().FailWith("O vínculo automático precisa de ao menos um critério.");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ConfiancaBaixa_Deve_RetornarFalha(VinculoAutomatico modelo)
    {
        Result<VinculoAutomatico> result =
            VinculoAutomatico.Criar(modelo.IdTransacao, NivelConfianca.Baixa, modelo.Criterios, modelo.RegistradoEm);

        result.Should().FailWith("A confiança não basta para um vínculo automático.");
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_CriteriosEmOutraOrdem_Deve_SerIgual(VinculoAutomatico modelo)
    {
        VinculoAutomatico vinculo = CriarComCriterios(modelo, CriterioSugestao.Beneficiario, CriterioSugestao.Valor);

        CriarComCriterios(modelo, CriterioSugestao.Valor, CriterioSugestao.Beneficiario).Should().Be(vinculo);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_CriterioAMais_Deve_SerDiferente(VinculoAutomatico modelo)
    {
        VinculoAutomatico vinculo = CriarComCriterios(modelo, CriterioSugestao.Beneficiario);

        CriarComCriterios(modelo, CriterioSugestao.Beneficiario, CriterioSugestao.Valor).Should().NotBe(vinculo);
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

    private static VinculoAutomatico CriarComCriterios(VinculoAutomatico modelo, params CriterioSugestao[] criterios) =>
        VinculoAutomatico.Criar(modelo.IdTransacao, modelo.Confianca, criterios, modelo.RegistradoEm).Value;
}
