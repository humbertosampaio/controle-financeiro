using AutoFixture;
using ControleFinanceiro.Agente;
using ControleFinanceiro.Agente.Avaliacao;
using ControleFinanceiro.Agente.Ferramentas;
using ControleFinanceiro.Agente.Options;
using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Mcp.Tests.Infraestrutura;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace ControleFinanceiro.Mcp.Tests.Agente;

/// <summary>
/// A avaliação inteira, montada pelo <see cref="ControleFinanceiro.Agente.DependencyInjection"/> como o host a monta,
/// contra um processo real do servidor em modo de avaliação, com um modelo roteirizado no lugar da Claude API. O mês
/// avaliado foi conciliado antes pelo servidor da fixture, no modo normal, como a conciliação de verdade.
/// </summary>
[Collection(AgenteCollection.Nome)]
public sealed class AvaliacaoConciliacaoTests : IAsyncLifetime
{
    /// <summary>A chave que o modelo roteirizado nunca manda a lugar nenhum.</summary>
    private const string ChaveFicticia = "chave-ficticia";

    private readonly ServidorMcpFixture _servidor;
    private readonly VinculoDeTeste _vinculo;
    private readonly BancoDeTeste _banco;
    private readonly List<ChatMessage[]> _enviadas = [];
    private readonly List<ChatOptions?> _opcoesEnviadas = [];

    public AvaliacaoConciliacaoTests(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
        _vinculo = new VinculoDeTeste(servidor);
        _banco = new BancoDeTeste(servidor);
    }

    public Task InitializeAsync() => _servidor.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, DomainAutoData]
    public async Task AvaliarAsync_Quando_UmaSugestaoCertaEOutraErrada_Deve_ContarUmAcertoEUmErro(MesReferencia mes, Fixture fixture)
    {
        MesConciliado conciliado = await GravarMesConciliadoAsync(fixture, mes);

        Result<RelatorioAvaliacao> result = await AvaliarAsync(conciliado, mes);

        RelatorioAvaliacao relatorio = result.Should().Succeed().Subject;
        relatorio.ComVinculoNoMes.Should().Be(new ContagemAvaliacao(Acerto: 1, Erro: 1, SemSugestao: 0, NaoAvaliada: 0, SugestaoIndevida: 0));
        relatorio.TaxaAcerto.Should().Be(0.5m);
        relatorio.Transacoes.Single(t => t.IdTransacao == conciliado.SaidaErrada.Id).IdDespesaSugerida.Should().Be(conciliado.DespesaLivre.Id);
    }

    [Theory, DomainAutoData]
    public async Task AvaliarAsync_Deve_OferecerAoModeloAsMesmasFerramentasDaConciliacao(MesReferencia mes, Fixture fixture)
    {
        MesConciliado conciliado = await GravarMesConciliadoAsync(fixture, mes);

        await AvaliarAsync(conciliado, mes);

        _opcoesEnviadas.Should().AllSatisfy(opcoes => opcoes!.Tools!.Select(ferramenta => ferramenta.Name).Should().BeEquivalentTo(
            Tools.ListarTransacoesSemVinculo,
            Tools.ListarDespesasPendentes,
            RegistrarSugestaoFerramenta.NomeRegistrarSugestao,
            RegistrarSugestaoFerramenta.NomeRegistrarSemSugestao));
    }

    [Theory, DomainAutoData]
    public async Task AvaliarAsync_Deve_NaoMandarOGabaritoAoModelo(MesReferencia mes, Fixture fixture)
    {
        MesConciliado conciliado = await GravarMesConciliadoAsync(fixture, mes);

        await AvaliarAsync(conciliado, mes);

        IEnumerable<string> textosEnviados = _enviadas[^1]
            .SelectMany(mensagem => mensagem.Contents)
            .Select(conteudo => conteudo switch
            {
                FunctionResultContent resultado => ResultadoFerramentaServidor.Ler(resultado.Result)?.ToJsonString() ?? resultado.Result?.ToString(),
                FunctionCallContent chamada => chamada.Name,
                TextContent texto => texto.Text,
                _ => null,
            })
            .OfType<string>();
        textosEnviados.Should().NotContain(texto => texto.Contains("vinculos", StringComparison.Ordinal)
            || texto.Contains(Tools.ListarVinculosConfirmados, StringComparison.Ordinal));
    }

    [Theory, DomainAutoData]
    public async Task AvaliarAsync_Deve_ManterOsVinculosGravados(MesReferencia mes, Fixture fixture)
    {
        MesConciliado conciliado = await GravarMesConciliadoAsync(fixture, mes);

        await AvaliarAsync(conciliado, mes);

        (await _banco.LerDespesaAsync(conciliado.DespesaCerta)).TransacaoVinculoConfirmado.Should().HaveValue(conciliado.SaidaCerta.Id);
        (await _banco.LerDespesaAsync(conciliado.DespesaDaErrada)).TransacaoVinculoConfirmado.Should().HaveValue(conciliado.SaidaErrada.Id);
        await _vinculo.DeveEstarPendenteAsync(conciliado.DespesaLivre, mes);
    }

    /// <summary>
    /// A sugestão atinge o limiar e é do par que o servidor vincularia sem perguntar: na avaliação, mesmo assim, nada é
    /// gravado.
    /// </summary>
    [Theory, DomainAutoData]
    public async Task AvaliarAsync_Quando_LimiarConfigurado_Deve_NaoGravarVinculo(MesReferencia mes, Fixture fixture)
    {
        MesConciliado conciliado = await GravarMesConciliadoAsync(fixture, mes);
        await _vinculo.DesfazerVinculoAsync(conciliado.SaidaErrada, conciliado.DespesaDaErrada);
        await _vinculo.AtribuirAliasAoBeneficiarioAsync(conciliado.SaidaErrada, conciliado.DespesaLivre);

        Result<RelatorioAvaliacao> result = await AvaliarAsync(conciliado, mes, limiar: NivelConfianca.Alta.Name);

        result.Should().Succeed().Which.Transacoes
            .Single(transacao => transacao.IdTransacao == conciliado.SaidaErrada.Id)
            .IdDespesaSugerida.Should().Be(conciliado.DespesaLivre.Id);
        Despesa despesaLivre = await _banco.LerDespesaAsync(conciliado.DespesaLivre);
        despesaLivre.UsaTransacao(conciliado.SaidaErrada.Id).Should().BeFalse();
        despesaLivre.VinculosAutomaticos.Should().BeEmpty();
    }

    /// <summary>Sem um usuário válido, o gabarito lança no servidor: a avaliação para antes de falar com o modelo.</summary>
    [Theory, DomainAutoData]
    public async Task AvaliarAsync_Quando_GabaritoLancaNoServidor_Deve_FalharSemChamarOModelo(MesReferencia mes)
    {
        IChatClient modelo = Substitute.For<IChatClient>();
        await using ServiceProvider servicos = MontarAgente(modelo);
        using AmbienteProcesso ambiente = new(ServidorMcpFixture.AmbienteServidor(_servidor.ConexaoDoContainer, idUsuario: null));

        Result<RelatorioAvaliacao> result = await servicos
            .GetRequiredService<AvaliacaoConciliacao>()
            .AvaliarAsync(mes, CancellationToken.None);

        result.Should().FailWith("A ferramenta listar_vinculos_confirmados do servidor MCP falhou; veja o log do servidor.");
        modelo.ReceivedCalls().Should().BeEmpty();
    }

    /// <summary>
    /// Duas saídas da conta no mês, cada uma vinculada a uma despesa Pix do mês, e uma terceira despesa pendente, que o
    /// modelo roteirizado sugere por engano para a segunda saída.
    /// </summary>
    private async Task<MesConciliado> GravarMesConciliadoAsync(Fixture fixture, MesReferencia mes)
    {
        Despesa despesaCerta = await _vinculo.GravarDespesaAsync(fixture, mes);
        Despesa despesaDaErrada = await _vinculo.GravarDespesaAsync(fixture, mes);
        Despesa despesaLivre = await _vinculo.GravarDespesaAsync(fixture, mes);
        IReadOnlyList<TransacaoConta> saidas = await _vinculo.GravarExtratoAsync(
            fixture,
            [
                fixture.Create<LancamentoConta>().NaContaComValor(mes.Inicio, valor: -100m),
                fixture.Create<LancamentoConta>().NaContaComValor(mes.Inicio, valor: -200m),
            ]);
        await _vinculo.GravarVinculoAsync(saidas[0], despesaCerta);
        await _vinculo.GravarVinculoAsync(saidas[1], despesaDaErrada);

        return new MesConciliado(saidas[0], despesaCerta, saidas[1], despesaDaErrada, despesaLivre);
    }

    /// <summary>
    /// O modelo roteirizado lista as duas, sugere a despesa certa para a primeira saída e a livre para a segunda, e conclui.
    /// </summary>
    private async Task<Result<RelatorioAvaliacao>> AvaliarAsync(MesConciliado conciliado, MesReferencia mes, string? limiar = null)
    {
        IChatClient modelo = Substitute.For<IChatClient>();
        modelo
            .GetResponseAsync(
                Arg.Do<IEnumerable<ChatMessage>>(mensagens => _enviadas.Add(mensagens.ToArray())),
                Arg.Do<ChatOptions?>(opcoes => _opcoesEnviadas.Add(opcoes)),
                Arg.Any<CancellationToken>())
            .Returns(
                Chamando(
                    new FunctionCallContent("1", Tools.ListarTransacoesSemVinculo, new Dictionary<string, object?>()),
                    new FunctionCallContent("2", Tools.ListarDespesasPendentes, new Dictionary<string, object?>())),
                Chamando(
                    new FunctionCallContent("3", RegistrarSugestaoFerramenta.NomeRegistrarSugestao, Sugestao(conciliado.SaidaCerta, conciliado.DespesaCerta)),
                    new FunctionCallContent("4", RegistrarSugestaoFerramenta.NomeRegistrarSugestao, Sugestao(conciliado.SaidaErrada, conciliado.DespesaLivre))),
                new ChatResponse(new ChatMessage(ChatRole.Assistant, "Concluído")));

        await using ServiceProvider servicos = MontarAgente(modelo, limiar);

        using AmbienteProcesso ambiente = new(ServidorMcpFixture.AmbienteServidor(_servidor.ConexaoDoContainer, _servidor.Usuario.Id));
        return await servicos.GetRequiredService<AvaliacaoConciliacao>().AvaliarAsync(mes, CancellationToken.None);
    }

    /// <summary>O container do host, com a DLL do servidor da fixture e uma chave fictícia; o destino da conciliação não é usado.</summary>
    private static ServiceProvider MontarAgente(IChatClient modelo, string? limiar = null)
    {
        Dictionary<string, string?> configuracao = new()
        {
            [$"{AgenteOptions.Secao}:{nameof(AgenteOptions.Modelo)}"] = "modelo",
            [$"{AgenteOptions.Secao}:{nameof(AgenteOptions.LimiarVinculoAutomatico)}"] = limiar,
            [$"{ServidorMcpOptions.Secao}:{nameof(ServidorMcpOptions.CaminhoDll)}"] = ServidorMcpFixture.DllServidor,
            [$"{AnthropicOptions.Secao}:{nameof(AnthropicOptions.ApiKey)}"] = ChaveFicticia,
        };

        ServiceCollection servicos = new();
        servicos
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(configuracao).Build())
            .AddAgente()
            .AddSingleton(Substitute.For<IDestinoSugestoes>())
            .Replace(ServiceDescriptor.Singleton(modelo));

        return servicos.BuildServiceProvider();
    }

    private static ChatResponse Chamando(params FunctionCallContent[] chamadas) => new(new ChatMessage(ChatRole.Assistant, chamadas.ToList<AIContent>()));

    private static Dictionary<string, object?> Sugestao(Transacao saida, Despesa despesa)
    {
        return new Dictionary<string, object?>
        {
            [Tools.Parametros.IdTransacao] = saida.Id.Value,
            [Tools.Parametros.IdDespesa] = despesa.Id.Value,
            ["confianca"] = NivelConfianca.Alta.Name,
            ["criterios"] = new[] { CriterioSugestao.Valor.Name },
            ["motivo"] = "O valor bate.",
        };
    }

    /// <param name="DespesaLivre">Pendente e sem vínculo: a sugestão errada da segunda saída.</param>
    private sealed record MesConciliado(
        Transacao SaidaCerta,
        Despesa DespesaCerta,
        Transacao SaidaErrada,
        Despesa DespesaDaErrada,
        Despesa DespesaLivre);
}
