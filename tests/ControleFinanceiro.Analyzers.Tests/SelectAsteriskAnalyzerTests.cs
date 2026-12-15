using Microsoft.CodeAnalysis;

namespace ControleFinanceiro.Analyzers.Tests;

public sealed class SelectAsteriskAnalyzerTests
{
    private readonly SelectAsteriskAnalyzer _analisador = new();

    [Theory]
    [InlineData(Literal)]
    [InlineData(Verbatim)]
    [InlineData(Raw)]
    [InlineData(Interpolado)]
    [InlineData(ComAliasMinusculo)]
    [InlineData(Distinct)]
    public async Task Analisar_Quando_SelectAsterisco_Deve_Apontar(string codigo)
    {
        Diagnostic[] apontados = await Analise.ApontarAsync(_analisador, codigo);

        apontados.Should().ContainSingle().Which.Id.Should().Be("CF0016");
    }

    [Theory]
    [InlineData(ColunasListadas)]
    [InlineData(CountAsterisco)]
    [InlineData(TextoSemSql)]
    [InlineData(Concatenado)]
    public async Task Analisar_Quando_SemSelectAsterisco_Deve_NaoApontar(string codigo)
    {
        Diagnostic[] apontados = await Analise.ApontarAsync(_analisador, codigo);

        apontados.Should().BeEmpty();
    }

    private const string Literal = """
        class C
        {
            string Sql() => "SELECT * FROM transacoes";
        }
        """;

    private const string Verbatim = """
        class C
        {
            string Sql() => @"SELECT
                * FROM transacoes";
        }
        """;

    private const string Raw = """"
        class C
        {
            string Sql() => """
                SELECT *
                FROM transacoes
                """;
        }
        """";

    private const string Interpolado = """
        class C
        {
            string Sql(int limite) => $"SELECT * FROM transacoes LIMIT {limite}";
        }
        """;

    private const string ComAliasMinusculo = """
        class C
        {
            string Sql() => "select distinct t.* from transacoes t";
        }
        """;

    private const string Distinct = """
        class C
        {
            string Sql() => "SELECT DISTINCT * FROM transacoes";
        }
        """;

    private const string Concatenado = """
        class C
        {
            string Sql() => "SELECT " + "* FROM transacoes";
        }
        """;

    private const string ColunasListadas = """
        class C
        {
            string Sql(int limite) => $"SELECT id, valor FROM transacoes LIMIT {limite}";
        }
        """;

    private const string CountAsterisco = """
        class C
        {
            string Sql() => "SELECT count(*) FROM transacoes";
        }
        """;

    private const string TextoSemSql = """
        class C
        {
            string Texto() => "Selecione * para todos";
        }
        """;
}
