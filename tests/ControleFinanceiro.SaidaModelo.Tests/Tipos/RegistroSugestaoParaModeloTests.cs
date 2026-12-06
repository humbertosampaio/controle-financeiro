using ControleFinanceiro.Agente.Ferramentas;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

/// <summary>A resposta da ferramenta local nunca devolve a sugestão nem texto livre ao modelo.</summary>
public sealed class RegistroSugestaoParaModeloTests
{
    [Fact]
    public void Serializar_Quando_Aceito_Deve_TerApenasOAceite()
    {
        JsonObject json = RegistroSugestaoParaModelo.Aceito().Serializar();

        JsonNode.DeepEquals(json, JsonNode.Parse("""{ "aceita": true }""")).Should().BeTrue();
    }

    [Fact]
    public void Serializar_Quando_Recusado_Deve_TerOAceiteEOMotivoDaRecusa()
    {
        JsonObject json = RegistroSugestaoParaModelo.Recusado(MotivoRecusaSugestao.DespesaJaSugerida).Serializar();

        JsonNode.DeepEquals(json, JsonNode.Parse("""{ "aceita": false, "recusa": "DespesaJaSugerida" }""")).Should().BeTrue();
    }
}
