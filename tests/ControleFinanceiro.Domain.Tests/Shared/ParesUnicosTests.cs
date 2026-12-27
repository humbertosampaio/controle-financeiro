using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Tests.Shared;

// Os pares são o assunto: as letras são o primeiro lado, e os números, o segundo.
public sealed class ParesUnicosTests
{
    [Fact]
    public void Construtor_Quando_CadaLadoSoAceitaOOutro_Deve_GuardarTodosNaOrdem()
    {
        ParesUnicos<string, int> sut = new([("b", 2), ("a", 1)]);

        sut.AsEnumerable().Should().Equal(("b", 2), ("a", 1));
    }

    [Fact]
    public void Construtor_Quando_PrimeiroAceitaDois_Deve_DescartarOsDois()
    {
        ParesUnicos<string, int> sut = new([("a", 1), ("a", 2), ("b", 3)]);

        sut.AsEnumerable().Should().Equal(("b", 3));
    }

    [Fact]
    public void Construtor_Quando_SegundoAceitaDois_Deve_DescartarOsDois()
    {
        ParesUnicos<string, int> sut = new([("a", 1), ("b", 1), ("c", 2)]);

        sut.AsEnumerable().Should().Equal(("c", 2));
    }

    // O "b" só aceita o 2, mas o 2 também aceita o "a": descartar o empate do "a" não torna o "b" único.
    [Fact]
    public void Construtor_Quando_EmpateEncadeado_Deve_FicarVazio()
    {
        ParesUnicos<string, int> sut = new([("a", 1), ("a", 2), ("b", 2)]);

        sut.AsEnumerable().Should().BeEmpty();
    }

    [Fact]
    public void Construtor_Quando_SemParesPossiveis_Deve_FicarVazio()
    {
        ParesUnicos<string, int> sut = new([]);

        sut.AsEnumerable().Should().BeEmpty();
    }
}
