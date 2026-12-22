using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Mcp.Tests.Infraestrutura;
using ControleFinanceiro.Tests.Shared.Respostas;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Mcp.Tests.Ferramentas;

/// <summary>
/// A sincronização do Open Finance pelo processo real, com a Pluggy da fixture numa porta fechada: confere a ligação da
/// ferramenta (o período e a falha) e a forma da saída, sem gravar nada. O caminho de sucesso fica nos testes da
/// sincronização na API, com a Pluggy simulada.
/// </summary>
[Collection(ServidorMcpCollection.Nome)]
public sealed class SincronizarOpenFinanceToolTests
{
    private const string InicioForaHistorico = "2000-01-01";
    private const string FimForaHistorico = "2000-01-31";

    private readonly ServidorMcpFixture _servidor;

    public SincronizarOpenFinanceToolTests(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
    }

    [Fact]
    public async Task Esquema_Deve_TerOInicioEOFimOpcionais()
    {
        McpClientTool ferramenta = await _servidor.ClienteMcp.ObterFerramentaAsync(Tools.SincronizarOpenFinance);

        JsonElement esquema = ferramenta.ProtocolTool.InputSchema;
        esquema.GetProperty("properties").EnumerateObject().Select(p => p.Name).Should().Equal("inicio", "fim");
        esquema.TryGetProperty("required", out _).Should().BeFalse();
    }

    [Fact]
    public async Task Meta_Deve_PedirAInteracaoDoUsuario()
    {
        McpClientTool ferramenta = await _servidor.ClienteMcp.ObterFerramentaAsync(Tools.SincronizarOpenFinance);

        ferramenta.ProtocolTool.Meta![ServidorMcpFixture.MetaInteracaoDoUsuario]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public async Task Anotacoes_Deve_GravarEChamarAFonteExterna()
    {
        McpClientTool ferramenta = await _servidor.ClienteMcp.ObterFerramentaAsync(Tools.SincronizarOpenFinance);

        ToolAnnotations anotacoes = ferramenta.ProtocolTool.Annotations!;
        anotacoes.ReadOnlyHint.Should().BeFalse();
        anotacoes.OpenWorldHint.Should().BeTrue();
    }

    [Fact]
    public async Task Sincronizar_Quando_PluggyIndisponivel_Deve_DevolverApenasOErro()
    {
        CallToolResult resultado = await _servidor.ClienteMcp.SincronizarOpenFinanceAsync();

        DeveTerApenasOErro(resultado.Json, ErrosParaModelo.Sincronizacao.Indisponivel);
    }

    // O período passa pela leitura e é recusado pela janela antes de chegar à Pluggy.
    [Fact]
    public async Task Sincronizar_Quando_PeriodoForaHistorico_Deve_DevolverApenasOErro()
    {
        CallToolResult resultado = await _servidor.ClienteMcp.SincronizarOpenFinanceAsync(InicioForaHistorico, FimForaHistorico);

        DeveTerApenasOErro(resultado.Json, ErrosParaModelo.Sincronizacao.PeriodoForaHistorico);
    }

    private static void DeveTerApenasOErro(JsonObject json, ErroParaModelo esperado)
    {
        json.Select(campo => campo.Key).Should().Equal("erro");
        ErroLido.DoEnvelope(json).Mensagem.Should().Be(esperado.Mensagem);
    }
}
