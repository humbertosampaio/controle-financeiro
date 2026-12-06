using ControleFinanceiro.Agente.Avaliacao;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Ferramentas;
using ControleFinanceiro.Application.IA;
using CSharpFunctionalExtensions;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using NSubstitute;

namespace ControleFinanceiro.Agente.Tests.Ferramentas;

public sealed class FerramentasPermitidasTests
{
    private readonly McpClient _cliente = Substitute.For<McpClient>();

    [Fact]
    public void Selecionar_Quando_ServidorAnunciaTodasComoLeitura_Deve_DevolverApenasAsDaLista()
    {
        McpClientTool[] anunciadas =
        [
            ApenasLeitura(Tools.ListarTransacoesSemVinculo),
            ApenasLeitura(Tools.ListarDespesasPendentes),
            ApenasLeitura(Tools.PreverVinculo),
            ApenasLeitura(Tools.ListarTransacoes),
            Ferramenta(Tools.ConfirmarVinculo, somenteLeitura: false),
        ];

        Result<FerramentasConciliacao> result = FerramentasPermitidas.Selecionar(anunciadas);

        FerramentasConciliacao ferramentas = result.Should().Succeed().Subject;
        ferramentas.Leitura.Select(ferramenta => ferramenta.Name).Should().Equal(Tools.ListarTransacoesSemVinculo, Tools.ListarDespesasPendentes);
        ferramentas.PreverVinculo.Name.Should().Be(Tools.PreverVinculo);
    }

    [Fact]
    public void Selecionar_Quando_FaltaFerramentaDaLista_Deve_Falhar()
    {
        McpClientTool[] anunciadas = [ApenasLeitura(Tools.ListarTransacoesSemVinculo), ApenasLeitura(Tools.PreverVinculo)];

        Result<FerramentasConciliacao> result = FerramentasPermitidas.Selecionar(anunciadas);

        result.Should().FailWith("O servidor MCP não anuncia a ferramenta listar_despesas_pendentes.");
    }

    [Fact]
    public void Selecionar_Quando_FerramentaDaListaNaoEhApenasLeitura_Deve_Falhar()
    {
        McpClientTool[] anunciadas =
        [
            ApenasLeitura(Tools.ListarTransacoesSemVinculo),
            ApenasLeitura(Tools.ListarDespesasPendentes),
            Ferramenta(Tools.PreverVinculo, somenteLeitura: false),
        ];

        Result<FerramentasConciliacao> result = FerramentasPermitidas.Selecionar(anunciadas);

        result.Should().FailWith("O servidor MCP não anuncia a ferramenta prever_vinculo como só leitura.");
    }

    [Fact]
    public void Leitura_Deve_NaoTerOGabarito()
    {
        FerramentasPermitidas.Leitura.Should().NotContain(Tools.ListarVinculosConciliados);
    }

    [Fact]
    public void SelecionarParaAvaliacao_Quando_ServidorAnunciaTodasComoLeitura_Deve_SepararOGabaritoDasDaConversa()
    {
        McpClientTool[] anunciadas =
        [
            ApenasLeitura(Tools.ListarTransacoesSemVinculo),
            ApenasLeitura(Tools.ListarDespesasPendentes),
            ApenasLeitura(Tools.PreverVinculo),
            ApenasLeitura(Tools.ListarVinculosConciliados),
            ApenasLeitura(Tools.ListarTransacoes),
        ];

        Result<FerramentasAvaliacao> result = FerramentasPermitidas.SelecionarParaAvaliacao(anunciadas);

        FerramentasAvaliacao ferramentas = result.Should().Succeed().Subject;
        ferramentas.Gabarito.Name.Should().Be(Tools.ListarVinculosConciliados);
        ferramentas.Conciliacao.Leitura.Select(ferramenta => ferramenta.Name).Should().Equal(Tools.ListarTransacoesSemVinculo, Tools.ListarDespesasPendentes);
        ferramentas.Conciliacao.PreverVinculo.Name.Should().Be(Tools.PreverVinculo);
    }

    [Fact]
    public void SelecionarParaAvaliacao_Quando_FaltaOGabarito_Deve_Falhar()
    {
        McpClientTool[] anunciadas =
        [
            ApenasLeitura(Tools.ListarTransacoesSemVinculo),
            ApenasLeitura(Tools.ListarDespesasPendentes),
            ApenasLeitura(Tools.PreverVinculo),
        ];

        Result<FerramentasAvaliacao> result = FerramentasPermitidas.SelecionarParaAvaliacao(anunciadas);

        result.Should().FailWith("O servidor MCP não anuncia a ferramenta listar_vinculos_conciliados.");
    }

    [Fact]
    public void SelecionarParaAvaliacao_Quando_GabaritoNaoEhApenasLeitura_Deve_Falhar()
    {
        McpClientTool[] anunciadas =
        [
            ApenasLeitura(Tools.ListarTransacoesSemVinculo),
            ApenasLeitura(Tools.ListarDespesasPendentes),
            ApenasLeitura(Tools.PreverVinculo),
            Ferramenta(Tools.ListarVinculosConciliados, somenteLeitura: false),
        ];

        Result<FerramentasAvaliacao> result = FerramentasPermitidas.SelecionarParaAvaliacao(anunciadas);

        result.Should().FailWith("O servidor MCP não anuncia a ferramenta listar_vinculos_conciliados como só leitura.");
    }

    private McpClientTool ApenasLeitura(string nome) => Ferramenta(nome, somenteLeitura: true);

    private McpClientTool Ferramenta(string nome, bool somenteLeitura)
    {
        Tool protocolo = new() { Name = nome, Annotations = new ToolAnnotations { ReadOnlyHint = somenteLeitura } };
        return new McpClientTool(_cliente, protocolo, McpJsonUtilities.DefaultOptions);
    }
}
