using ControleFinanceiro.Agente.Avaliacao;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Ferramentas;
using ControleFinanceiro.Application.IA;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.AI;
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
        FerramentasPermitidas.Leitura.Should().NotContain(Tools.ListarVinculosConfirmados);
    }

    [Fact]
    public void SelecionarParaAvaliacao_Quando_ServidorAnunciaTodasComoLeitura_Deve_SepararOGabaritoDasDaConversa()
    {
        McpClientTool[] anunciadas =
        [
            ApenasLeitura(Tools.ListarTransacoesSemVinculo),
            ApenasLeitura(Tools.ListarDespesasPendentes),
            ApenasLeitura(Tools.PreverVinculo),
            ApenasLeitura(Tools.ListarVinculosConfirmados),
            ApenasLeitura(Tools.ListarTransacoes),
        ];

        Result<FerramentasAvaliacao> result = FerramentasPermitidas.SelecionarParaAvaliacao(anunciadas);

        FerramentasAvaliacao ferramentas = result.Should().Succeed().Subject;
        ferramentas.Gabarito.Name.Should().Be(Tools.ListarVinculosConfirmados);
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

        result.Should().FailWith("O servidor MCP não anuncia a ferramenta listar_vinculos_confirmados.");
    }

    [Fact]
    public void SelecionarParaAvaliacao_Quando_GabaritoNaoEhApenasLeitura_Deve_Falhar()
    {
        McpClientTool[] anunciadas =
        [
            ApenasLeitura(Tools.ListarTransacoesSemVinculo),
            ApenasLeitura(Tools.ListarDespesasPendentes),
            ApenasLeitura(Tools.PreverVinculo),
            Ferramenta(Tools.ListarVinculosConfirmados, somenteLeitura: false),
        ];

        Result<FerramentasAvaliacao> result = FerramentasPermitidas.SelecionarParaAvaliacao(anunciadas);

        result.Should().FailWith("O servidor MCP não anuncia a ferramenta listar_vinculos_confirmados como só leitura.");
    }

    [Fact]
    public void SelecionarVinculoAutomatico_Quando_Anunciada_Deve_DevolverAFerramentaQueGrava()
    {
        McpClientTool[] anunciadas = [ApenasLeitura(Tools.PreverVinculo), Ferramenta(Tools.VincularAutomaticamente, somenteLeitura: false)];

        Result<AIFunction> result = FerramentasPermitidas.SelecionarVinculoAutomatico(anunciadas);

        result.Should().Succeed().Which.Name.Should().Be(Tools.VincularAutomaticamente);
    }

    /// <summary>O servidor publicado antes da ferramenta: a falha diz o que fazer.</summary>
    [Fact]
    public void SelecionarVinculoAutomatico_Quando_NaoAnunciada_Deve_Falhar()
    {
        Result<AIFunction> result = FerramentasPermitidas.SelecionarVinculoAutomatico([ApenasLeitura(Tools.PreverVinculo)]);

        result.Should().FailWith(
            "O servidor MCP não anuncia a ferramenta vincular_automaticamente. Publique o servidor com pwsh scripts/PublicarMcp.ps1.");
    }

    [Fact]
    public void SelecionarConfirmacaoVinculo_Quando_Anunciada_Deve_DevolverAFerramentaQueGrava()
    {
        McpClientTool[] anunciadas = [ApenasLeitura(Tools.PreverVinculo), Ferramenta(Tools.ConfirmarVinculo, somenteLeitura: false)];

        Result<AIFunction> result = FerramentasPermitidas.SelecionarConfirmacaoVinculo(anunciadas);

        result.Should().Succeed().Which.Name.Should().Be(Tools.ConfirmarVinculo);
    }

    [Fact]
    public void SelecionarConfirmacaoVinculo_Quando_NaoAnunciada_Deve_Falhar()
    {
        Result<AIFunction> result = FerramentasPermitidas.SelecionarConfirmacaoVinculo([ApenasLeitura(Tools.PreverVinculo)]);

        result.Should().FailWith(
            "O servidor MCP não anuncia a ferramenta confirmar_vinculo. Publique o servidor com pwsh scripts/PublicarMcp.ps1.");
    }

    [Fact]
    public void Selecionar_Quando_ServidorAnunciaAQueGrava_Deve_DeixalaDeForaDasDaConversa()
    {
        McpClientTool[] anunciadas =
        [
            ApenasLeitura(Tools.ListarTransacoesSemVinculo),
            ApenasLeitura(Tools.ListarDespesasPendentes),
            ApenasLeitura(Tools.PreverVinculo),
            Ferramenta(Tools.VincularAutomaticamente, somenteLeitura: false),
        ];

        Result<FerramentasConciliacao> result = FerramentasPermitidas.Selecionar(anunciadas);

        result.Should().Succeed().Which.Leitura.Select(ferramenta => ferramenta.Name)
            .Should().Equal(Tools.ListarTransacoesSemVinculo, Tools.ListarDespesasPendentes);
    }

    private McpClientTool ApenasLeitura(string nome) => Ferramenta(nome, somenteLeitura: true);

    private McpClientTool Ferramenta(string nome, bool somenteLeitura)
    {
        Tool protocolo = new() { Name = nome, Annotations = new ToolAnnotations { ReadOnlyHint = somenteLeitura } };
        return new McpClientTool(_cliente, protocolo, McpJsonUtilities.DefaultOptions);
    }
}
