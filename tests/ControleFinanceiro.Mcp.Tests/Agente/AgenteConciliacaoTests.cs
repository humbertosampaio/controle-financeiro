using AutoFixture;
using ControleFinanceiro.Agente;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Ferramentas;
using ControleFinanceiro.Agente.Options;
using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Mcp.Tests.Infraestrutura;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using NSubstitute;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Mcp.Tests.Agente;

/// <summary>
/// O agente inteiro, montado pelo <see cref="ControleFinanceiro.Agente.DependencyInjection"/> como o host o monta, contra um
/// processo real do servidor, que herda do teste o ambiente apontado para o banco do container, com um modelo roteirizado
/// no lugar da Claude API. Confere tudo o que o agente manda ao modelo.
/// </summary>
[Collection(ServidorMcpCollection.Nome)]
public sealed class AgenteConciliacaoTests : IAsyncLifetime
{
    private static readonly string[] _camposTransacao = ["id", "data", "valor", "descricao", "contraparte"];
    private static readonly string[] _camposDespesaPendente = ["despesa", "beneficiario"];
    private static readonly string[] _camposDespesa = ["id", "descricao", "dataOcorrencia", "valor", "mes", "status"];
    private static readonly string[] _camposBeneficiario = ["nome", "aliases"];

    /// <summary>A chave que o modelo roteirizado nunca manda a lugar nenhum.</summary>
    private const string ChaveFicticia = "chave-ficticia";

    private readonly ServidorMcpFixture _servidor;
    private readonly VinculoDeTeste _vinculo;
    private readonly IDestinoSugestoes _destinoSugestoes = Substitute.For<IDestinoSugestoes>();
    private readonly List<ChatMessage[]> _enviadas = [];
    private readonly List<ChatOptions?> _opcoesEnviadas = [];

    public AgenteConciliacaoTests(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
        _vinculo = new VinculoDeTeste(servidor);
    }

    public Task InitializeAsync() => _servidor.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ModeloSugereOPar_Deve_EntregarASugestaoAceitaPeloServidor(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);

        Result<RelatoConciliacao> result = await ConciliarAsync(saida, despesa);

        result.Should().Succeed().Which.QuantidadeAceitas.Should().Be(1);
        await _destinoSugestoes.Received(1).EntregarAsync(
            Arg.Is<SugestaoVinculo>(sugestao => sugestao.IdTransacao == saida.Id && sugestao.IdDespesa == despesa.Id),
            Arg.Any<CancellationToken>());
    }

    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Deve_MandarAoModeloApenasAProjecaoMinima(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);

        await ConciliarAsync(saida, despesa);

        JsonObject[] listagens = ResultadosDevolvidos().Select(ResultadoFerramentaServidor.Ler).OfType<JsonObject>().ToArray();
        JsonObject transacoes = listagens.Single(json => json.ContainsKey("transacoes"));
        JsonObject despesas = listagens.Single(json => json.ContainsKey("despesasPendentes"));
        transacoes["transacoes"]!.AsArray().Should().NotBeEmpty().And.AllSatisfy(item => Campos(item).Should().BeSubsetOf(_camposTransacao));
        despesas["despesasPendentes"]!.AsArray().Should().NotBeEmpty().And.AllSatisfy(item =>
        {
            Campos(item).Should().BeEquivalentTo(_camposDespesaPendente);
            Campos(item!["despesa"]).Should().BeEquivalentTo(_camposDespesa);
            Campos(item["beneficiario"]).Should().BeEquivalentTo(_camposBeneficiario);
        });
    }

    /// <summary>A resposta da ferramenta local é a única que não vem do servidor: só o aceite, sem a sugestão.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Deve_DevolverDoRegistroApenasOAceite(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);

        await ConciliarAsync(saida, despesa);

        object? registro = ResultadosDevolvidos().Single(resultado => ResultadoFerramentaServidor.Ler(resultado) is null);
        JsonNode.Parse(registro!.ToString()!)!.AsObject().Select(campo => campo.Key).Should().Equal("aceita");
    }

    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Deve_OferecerApenasAsListagensEAsFerramentasLocais(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);

        await ConciliarAsync(saida, despesa);

        _opcoesEnviadas.Should().AllSatisfy(opcoes => opcoes!.Tools!.Select(ferramenta => ferramenta.Name).Should().BeEquivalentTo(
            Tools.ListarTransacoesSemVinculo,
            Tools.ListarDespesasPendentes,
            RegistrarSugestaoFerramenta.NomeRegistrarSugestao,
            RegistrarSugestaoFerramenta.NomeRegistrarSemSugestao));
    }

    /// <summary>A partida do host barra a configuração inválida, com a chave da configuração na falha e sem o valor.</summary>
    [Fact]
    public async Task AddAgente_Quando_SemChaveAnthropic_Deve_ImpedirAPartida()
    {
        await using ServiceProvider servicos = MontarAgente(Substitute.For<IChatClient>(), chaveAnthropic: null);

        Func<Task> partida = async () => await servicos.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(CancellationToken.None);

        (await partida.Should().ThrowExactlyAsync<OptionsValidationException>())
            .Which.Failures.Should().Equal("Anthropic:ApiKey: 'Api Key' deve ser informado.");
    }

    /// <summary>Uma saída da conta e uma despesa Pix pendente no mês dela, que a saída pode pagar.</summary>
    private async Task<(Transacao Saida, Despesa Despesa)> GravarSaidaEDespesaMesmoMesAsync(Fixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        Transacao saida = await _vinculo.GravarExtratoAsync(fixture, fixture.Create<LancamentoConta>().SemCategoria().ComoSaida());
        Despesa despesa = await _vinculo.GravarDespesaAsync(fixture, saida.Data);
        return (saida, despesa);
    }

    /// <summary>
    /// O modelo roteirizado lista as duas, sugere a despesa para a saída e conclui, no mês da saída. A partida valida as
    /// opções, como no host.
    /// </summary>
    private async Task<Result<RelatoConciliacao>> ConciliarAsync(Transacao saida, Despesa despesa)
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
                Chamando(new FunctionCallContent("3", RegistrarSugestaoFerramenta.NomeRegistrarSugestao, Sugestao(saida, despesa))),
                new ChatResponse(new ChatMessage(ChatRole.Assistant, "Concluído")));

        await using ServiceProvider servicos = MontarAgente(modelo);
        await servicos.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(CancellationToken.None);

        MesReferencia mes = saida.Data;
        using AmbienteProcesso ambiente = new(ServidorMcpFixture.AmbienteServidor(_servidor.ConexaoDoContainer, _servidor.Usuario.Id));
        return await servicos.GetRequiredService<AgenteConciliacao>().ConciliarAsync(mes.Ano, mes.Mes, CancellationToken.None);
    }

    /// <summary>
    /// O container do host, com a configuração do <c>appsettings.json</c> dele trocada pela do teste: a DLL do servidor da
    /// fixture e uma chave fictícia, que o modelo roteirizado nunca manda a lugar nenhum.
    /// </summary>
    private ServiceProvider MontarAgente(IChatClient modelo, string? chaveAnthropic = ChaveFicticia)
    {
        Dictionary<string, string?> configuracao = new()
        {
            [$"{AgenteOptions.Secao}:{nameof(AgenteOptions.Modelo)}"] = "modelo",
            [$"{ServidorMcpOptions.Secao}:{nameof(ServidorMcpOptions.CaminhoDll)}"] = ServidorMcpFixture.DllServidor,
            [$"{AnthropicOptions.Secao}:{nameof(AnthropicOptions.ApiKey)}"] = chaveAnthropic,
        };

        ServiceCollection servicos = new();
        servicos
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(configuracao).Build())
            .AddAgente()
            .AddSingleton(_destinoSugestoes)
            .Replace(ServiceDescriptor.Singleton(modelo));

        return servicos.BuildServiceProvider();
    }

    /// <summary>Os resultados de ferramenta que voltaram ao modelo, na última ida, que leva a conversa inteira.</summary>
    private IEnumerable<object?> ResultadosDevolvidos()
    {
        return _enviadas[^1]
            .SelectMany(mensagem => mensagem.Contents)
            .OfType<FunctionResultContent>()
            .Select(resultado => resultado.Result);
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

    private static IEnumerable<string> Campos(JsonNode? objeto) => objeto!.AsObject().Select(campo => campo.Key);
}
