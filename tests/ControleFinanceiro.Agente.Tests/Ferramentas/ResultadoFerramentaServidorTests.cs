using ControleFinanceiro.Agente.Ferramentas;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.AI;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Agente.Tests.Ferramentas;

public sealed class ResultadoFerramentaServidorTests
{
    private const string Objeto = """{ "mes": "03/2026" }""";

    [Fact]
    public void Ler_Quando_TextoComObjetoJson_Deve_DevolverOObjeto()
    {
        JsonObject? json = ResultadoFerramentaServidor.Ler(new TextContent(Objeto));

        json!["mes"]!.GetValue<string>().Should().Be("03/2026");
    }

    [Fact]
    public void Ler_Quando_ListaDeConteudos_Deve_LerOPrimeiroTexto()
    {
        AIContent[] conteudos = [new DataContent(new byte[] { 1 }, "image/png"), new TextContent(Objeto)];

        JsonObject? json = ResultadoFerramentaServidor.Ler(conteudos);

        json!["mes"]!.GetValue<string>().Should().Be("03/2026");
    }

    [Fact]
    public void Ler_Quando_TextoNaoEhJson_Deve_DevolverNulo()
    {
        ResultadoFerramentaServidor.Ler(new TextContent("texto solto")).Should().BeNull();
    }

    /// <summary>O que o cliente MCP entrega quando a ferramenta lança no servidor, como com o banco fora do ar.</summary>
    [Fact]
    public void Ler_Quando_FerramentaLancouNoServidor_Deve_DevolverNulo()
    {
        JsonElement resultado = JsonElement.Parse("""{ "content": [{ "type": "text", "text": "An error occurred." }], "isError": true }""");

        ResultadoFerramentaServidor.Ler(resultado).Should().BeNull();
    }

    [Fact]
    public void LerLista_Quando_ListaPresente_Deve_DevolverALista()
    {
        LerLista("""{ "itens": [1, 2] }""").Should().Succeed().Which.Should().HaveCount(2);
    }

    /// <summary>O mês sem transações, que não é o mês que não foi lido.</summary>
    [Fact]
    public void LerLista_Quando_ListaVazia_Deve_TerSucesso()
    {
        LerLista("""{ "itens": [] }""").Should().Succeed().Which.Should().BeEmpty();
    }

    [Fact]
    public void LerLista_Quando_EnvelopeDeErro_Deve_FalharComAMensagemDele()
    {
        LerLista("""{ "erro": { "mensagem": "O mês é inválido." } }""")
            .Should().FailWith("A ferramenta listar_itens do servidor MCP devolveu erro: O mês é inválido.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Objeto)]
    [InlineData("""{ "erro": "texto solto" }""")]
    [InlineData("""{ "erro": {} }""")]
    public void LerLista_Quando_SemAListaNemAMensagem_Deve_FalharComOTextoFixo(string? json)
    {
        LerLista(json).Should().FailWith("A ferramenta listar_itens do servidor MCP falhou; veja o log do servidor.");
    }

    private static Result<JsonArray> LerLista(string? json)
    {
        JsonObject? conteudo = json is null ? null : JsonNode.Parse(json)!.AsObject();
        return ResultadoFerramentaServidor.LerLista("listar_itens", conteudo, "itens");
    }
}
