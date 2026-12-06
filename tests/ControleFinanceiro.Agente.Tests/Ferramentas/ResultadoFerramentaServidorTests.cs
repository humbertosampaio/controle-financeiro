using ControleFinanceiro.Agente.Ferramentas;
using Microsoft.Extensions.AI;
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

    /// <summary>A resposta fixa que a conversa devolve no lugar de uma ferramenta que lançou.</summary>
    [Fact]
    public void Ler_Quando_NaoEhConteudo_Deve_DevolverNulo()
    {
        ResultadoFerramentaServidor.Ler(Objeto).Should().BeNull();
    }
}
