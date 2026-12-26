using ControleFinanceiro.Domain.Sugestoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Sugestoes;

public sealed class CriteriosSugestaoTests
{
    [Fact]
    public void Criar_Quando_ForaDeOrdemERepetido_Deve_GuardarUmaVezEmOrdemDoCodigo()
    {
        Result<CriteriosSugestao> result =
            CriteriosSugestao.Criar([CriterioSugestao.Data, CriterioSugestao.Beneficiario, CriterioSugestao.Data]);

        result.Should().Succeed().Which.Itens.Should().Equal(CriterioSugestao.Beneficiario, CriterioSugestao.Data);
    }

    [Fact]
    public void Criar_Quando_SemCriterio_Deve_RetornarFalha()
    {
        Result<CriteriosSugestao> result = CriteriosSugestao.Criar([]);

        result.Should().FailWith("A sugestão precisa de ao menos um critério.");
    }

    [Fact]
    public void Equals_Quando_EmOutraOrdem_Deve_SerIgual()
    {
        CriteriosSugestao criterios = CriteriosSugestao.Criar([CriterioSugestao.Beneficiario, CriterioSugestao.Valor]).Value;

        CriteriosSugestao.Criar([CriterioSugestao.Valor, CriterioSugestao.Beneficiario]).Value.Should().Be(criterios);
    }

    [Fact]
    public void Equals_Quando_CriterioAMais_Deve_SerDiferente()
    {
        CriteriosSugestao criterios = CriteriosSugestao.Criar([CriterioSugestao.Beneficiario]).Value;

        CriteriosSugestao.Criar([CriterioSugestao.Beneficiario, CriterioSugestao.Valor]).Value.Should().NotBe(criterios);
    }
}
