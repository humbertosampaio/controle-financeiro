using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Importacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Importacoes;

public sealed class ReferenciaOpenFinanceTests
{
    [Theory, MemberData(nameof(ValoresVazios))]
    public void Criar_Quando_ValorVazio_Deve_RetornarFalha(string? valor)
    {
        Result<ReferenciaOpenFinance> result = ReferenciaOpenFinance.Criar(valor);

        result.Should().FailWith("A referência da origem do Open Finance é obrigatória");
    }

    [Theory, AutoData]
    public void Criar_Quando_EspacosNasPontas_Deve_RetornarReferenciaAparada(string valor)
    {
        Result<ReferenciaOpenFinance> result = ReferenciaOpenFinance.Criar($"  {valor}	 ");

        result.Should().Succeed().And.Subject.Value.Value.Should().Be(valor);
    }

    public static readonly TheoryData<string?> ValoresVazios = new(string.Empty, null, "   ", "\t");
}
