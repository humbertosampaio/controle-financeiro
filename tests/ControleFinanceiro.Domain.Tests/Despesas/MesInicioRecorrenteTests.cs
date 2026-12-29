using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Despesas;

public sealed class MesInicioRecorrenteTests
{
    [Theory, DomainAutoData]
    public void Criar_Quando_MesPosteriorAoLimite_Deve_GuardarOMes(MesReferencia mes)
    {
        Result<MesInicioRecorrente> result = MesInicioRecorrente.Criar(mes);

        result.Should().Succeed().Which.Value.Should().Be(mes);
    }

    [Fact]
    public void Criar_Quando_Janeiro1970_Deve_GuardarOMes()
    {
        MesReferencia limite = MesReferencia.Criar(mes: 1, ano: 1970).Value;

        Result<MesInicioRecorrente> result = MesInicioRecorrente.Criar(limite);

        result.Should().Succeed().Which.Value.Should().Be(limite);
    }

    [Fact]
    public void Criar_Quando_Dezembro1969_Deve_RetornarFalha()
    {
        MesReferencia mesAnteriorLimite = MesReferencia.Criar(mes: 12, ano: 1969).Value;

        Result<MesInicioRecorrente> result = MesInicioRecorrente.Criar(mesAnteriorLimite);

        result.Should().FailWith("O mês de início de uma despesa recorrente deve ser 01/1970 ou posterior. Valor fornecido: 12/1969");
    }
}
