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

    /// <summary>O erro também é resposta: quem lê o campo depois é que o distingue do que foi pedido.</summary>
    [Theory]
    [InlineData(Objeto)]
    [InlineData("""{ "erro": { "mensagem": "O mês é inválido." } }""")]
    public void ConferirResposta_Quando_ObjetoPresente_Deve_TerSucesso(string json)
    {
        ConferirResposta(json).Should().Succeed();
    }

    [Fact]
    public void ConferirResposta_Quando_ConteudoNulo_Deve_FalharComOTextoFixo()
    {
        ConferirResposta(json: null).Should().FailWith("A ferramenta ver_item do servidor MCP falhou; veja o log do servidor.");
    }

    [Fact]
    public void LerTexto_Quando_TextoPresente_Deve_DevolverOTexto()
    {
        LerTexto(Objeto).Should().SucceedWith("03/2026");
    }

    [Fact]
    public void LerTexto_Quando_EnvelopeDeErro_Deve_FalharComAMensagemDele()
    {
        LerTexto("""{ "erro": { "mensagem": "O mês é inválido." } }""")
            .Should().FailWith("A ferramenta ver_item do servidor MCP devolveu erro: O mês é inválido.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("""{ "mes": null }""")]
    [InlineData("""{ "mes": 3 }""")]
    public void LerTexto_Quando_SemOTextoNemAMensagem_Deve_FalharComOTextoFixo(string? json)
    {
        LerTexto(json).Should().FailWith("A ferramenta ver_item do servidor MCP falhou; veja o log do servidor.");
    }

    [Fact]
    public void ConferirSucesso_Quando_ObjetoSemErro_Deve_TerSucesso()
    {
        ConferirSucesso(Objeto).Should().Succeed();
    }

    [Fact]
    public void ConferirSucesso_Quando_EnvelopeDeErro_Deve_FalharComAMensagemDele()
    {
        ConferirSucesso("""{ "erro": { "mensagem": "O vínculo é ambíguo." } }""")
            .Should().FailWith("A ferramenta gravar_item do servidor MCP devolveu erro: O vínculo é ambíguo.");
    }

    /// <summary>Sem o objeto, ou com um erro que não se lê, não dá para dizer que gravou.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("""{ "erro": "texto solto" }""")]
    [InlineData("""{ "erro": {} }""")]
    public void ConferirSucesso_Quando_SemObjetoOuComErroIlegivel_Deve_FalharComOTextoFixo(string? json)
    {
        ConferirSucesso(json).Should().FailWith("A ferramenta gravar_item do servidor MCP falhou; veja o log do servidor.");
    }

    private static Result<JsonArray> LerLista(string? json) => ResultadoFerramentaServidor.LerLista("listar_itens", LerConteudo(json), "itens");

    private static Result<JsonObject> ConferirResposta(string? json) => ResultadoFerramentaServidor.ConferirResposta("ver_item", LerConteudo(json));

    private static Result<string> LerTexto(string? json) => ResultadoFerramentaServidor.LerTexto("ver_item", LerConteudo(json), "mes");

    private static Result ConferirSucesso(string? json) => ResultadoFerramentaServidor.ConferirSucesso("gravar_item", LerConteudo(json));

    private static JsonObject? LerConteudo(string? json) => json is null ? null : JsonNode.Parse(json)!.AsObject();
}
