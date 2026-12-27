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
using ModelContextProtocol.Client;
using NSubstitute;
using System.Globalization;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Mcp.Tests.Agente;

/// <summary>
/// O agente inteiro, montado pelo <see cref="ControleFinanceiro.Agente.DependencyInjection"/> como o host o monta, contra um
/// processo real do servidor, que herda do teste o ambiente apontado para o banco do container, com um modelo roteirizado
/// no lugar da Claude API. Confere tudo o que o agente manda ao modelo.
/// </summary>
[Collection(AgenteCollection.Nome)]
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
    private readonly PagamentoFaturaDeTeste _fatura;
    private readonly IDestinoSugestoes _destinoSugestoes = Substitute.For<IDestinoSugestoes>();
    private readonly List<ChatMessage[]> _enviadas = [];
    private readonly List<ChatOptions?> _opcoesEnviadas = [];

    public AgenteConciliacaoTests(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
        _vinculo = new VinculoDeTeste(servidor);
        _fatura = new PagamentoFaturaDeTeste(servidor);
    }

    public Task InitializeAsync() => _servidor.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ModeloSugereOPar_Deve_EntregarASugestaoAceitaPeloServidor(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);

        Result<RelatoConciliacao> result = await ConciliarAsync(saida.Data, MontarRoteiroSugestao(saida, despesa));

        SugestaoVinculo aceita = result.Should().Succeed().Which.Aceitas.Should().ContainSingle().Which;
        aceita.IdTransacao.Should().Be(saida.Id);
        aceita.IdDespesa.Should().Be(despesa.Id);
        await _destinoSugestoes.Received(1).EntregarAsync(aceita, Arg.Any<CancellationToken>());
    }

    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Deve_MandarAoModeloApenasAProjecaoMinima(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);

        await ConciliarAsync(saida.Data, MontarRoteiroSugestao(saida, despesa));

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

        await ConciliarAsync(saida.Data, MontarRoteiroSugestao(saida, despesa));

        LerRegistroDevolvido().AsObject().Select(campo => campo.Key).Should().Equal("aceita");
    }

    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Deve_OferecerApenasAsListagensEAsFerramentasLocais(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);

        await ConciliarAsync(saida.Data, MontarRoteiroSugestao(saida, despesa));

        _opcoesEnviadas.Should().AllSatisfy(opcoes => opcoes!.Tools!.Select(ferramenta => ferramenta.Name).Should().BeEquivalentTo(
            Tools.ListarTransacoesSemVinculo,
            Tools.ListarDespesasPendentes,
            RegistrarSugestaoFerramenta.NomeRegistrarSugestao,
            RegistrarSugestaoFerramenta.NomeRegistrarSemSugestao));
    }

    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ModeloPedeFerramentaNaoOferecida_Deve_ResponderSemExecutar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);
        Dictionary<string, object?> par = new()
        {
            [Tools.Parametros.IdTransacao] = saida.Id.Value,
            [Tools.Parametros.IdDespesa] = despesa.Id.Value,
        };

        await ConciliarAsync(saida.Data, [Chamando(new FunctionCallContent("1", Tools.ConfirmarVinculo, par)), Concluindo()]);

        ResultadosDevolvidos().Should().Equal("Ferramenta desconhecida: nada foi executado.");
        await _vinculo.DeveEstarPendenteAsync(despesa, saida.Data);
    }

    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ModeloPassaDoMaximoIteracoes_Deve_Falhar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);

        Result<RelatoConciliacao> result = await ConciliarAsync(saida.Data, MontarRoteiroSugestao(saida, despesa), maximoIteracoes: 2);

        result.Should().FailWith("A conciliação passou de 2 idas ao modelo sem terminar; as sugestões já entregues ficam.");
    }

    /// <summary>A compra do cartão não paga a despesa Pix: só a prévia do servidor sabe disso.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ServidorRecusaOPar_Deve_RecusarSemEntregar(Fixture fixture)
    {
        Transacao compra = await _fatura.GravarCompraSemCobrancaAsync(fixture);
        Despesa despesa = await _vinculo.GravarDespesaAsync(fixture, compra.Data);

        await ConciliarAsync(compra.Data, MontarRoteiroSugestao(compra, despesa));

        await DeveTerRecusadoSemEntregarAsync();
    }

    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_UsuarioDesfezOVinculo_Deve_RecusarSemEntregar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);
        await _vinculo.GravarVinculoDesfeitoAsync(saida, despesa);

        await ConciliarAsync(saida.Data, MontarRoteiroSugestao(saida, despesa));

        await DeveTerRecusadoSemEntregarAsync();
    }

    /// <summary>
    /// Só a prévia vai a um segundo servidor, sem usuário válido, em que ela lança: a falha não se passa por par incompatível
    /// nem para a conversa, e a transação fica sem avaliação, mesmo que o modelo tente registrá-la sem sugestão.
    /// </summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_PreviaLancaNoServidor_Deve_SeguirSemEntregar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);
        await using McpClient clienteSemUsuario = await ServidorMcpFixture.IniciarClienteMcpAsync(_servidor.ConexaoDoContainer, idUsuario: null);
        FerramentasConciliacao ferramentasFixture = FerramentasPermitidas.Selecionar(await _servidor.ClienteMcp.ListToolsAsync()).Value;
        FerramentasConciliacao ferramentasSemUsuario = FerramentasPermitidas.Selecionar(await clienteSemUsuario.ListToolsAsync()).Value;

        Result<RelatoConciliacao> result = await ConciliarComFerramentasAsync(
            saida.Data,
            [
                .. MontarRoteiroSugestao(saida, despesa)[..^1],
                Chamando(new FunctionCallContent(
                    "4",
                    RegistrarSugestaoFerramenta.NomeRegistrarSemSugestao,
                    MontarArgumentosSemSugestao(saida, "O servidor falhou."))),
                Concluindo(),
            ],
            new FerramentasConciliacao(ferramentasFixture.Leitura, ferramentasSemUsuario.PreverVinculo));

        RelatoConciliacao relato = result.Should().Succeed().Subject;
        relato.NaoAvaliadas.Should().Equal(saida.Id);
        relato.SemSugestao.Should().BeEmpty();
        LerRegistrosDevolvidos().Should().HaveCount(2).And.AllSatisfy(DeveSerPreviaIndisponivel);
        await _destinoSugestoes.DidNotReceiveWithAnyArgs().EntregarAsync(default!, default);
    }

    /// <summary>O servidor caiu depois das listagens: a exceção da prévia tem o mesmo destino da falha dentro do servidor.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ServidorEncerradoNaPrevia_Deve_SeguirSemEntregar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);
        FerramentasConciliacao ferramentasFixture = FerramentasPermitidas.Selecionar(await _servidor.ClienteMcp.ListToolsAsync()).Value;
        FerramentasConciliacao ferramentasEncerradas = await ObterFerramentasServidorEncerradoAsync();

        Result<RelatoConciliacao> result = await ConciliarComFerramentasAsync(
            saida.Data,
            MontarRoteiroSugestao(saida, despesa),
            new FerramentasConciliacao(ferramentasFixture.Leitura, ferramentasEncerradas.PreverVinculo));

        result.Should().Succeed().Which.NaoAvaliadas.Should().Equal(saida.Id);
        DeveSerPreviaIndisponivel(LerRegistroDevolvido());
        await _destinoSugestoes.DidNotReceiveWithAnyArgs().EntregarAsync(default!, default);
    }

    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ModeloRegistraSemSugestao_Deve_RelatarATransacaoComOMotivo(Fixture fixture)
    {
        const string Motivo = "Nenhuma despesa pendente serve.";
        (Transacao saida, _) = await GravarSaidaEDespesaMesmoMesAsync(fixture);

        Result<RelatoConciliacao> result = await ConciliarAsync(
            saida.Data,
            [
                ListandoOutroMes(saida.Data),
                Chamando(new FunctionCallContent("3", RegistrarSugestaoFerramenta.NomeRegistrarSemSugestao, MontarArgumentosSemSugestao(saida, Motivo))),
                Concluindo(),
            ]);

        result.Should().Succeed().Which.SemSugestao.Should().Equal(new TransacaoSemSugestao(saida.Id, (TextoObrigatorio)Motivo));
    }

    /// <summary>
    /// Um argumento que não converte faz a ferramenta local lançar, e a mensagem da exceção, que pode trazer o que o modelo
    /// mandou, não volta a ele.
    /// </summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_FerramentaLanca_Deve_ResponderSemAMensagemDaExcecao(MesReferencia mes, Guid idDespesa)
    {
        const string Marcador = "conta 12345-6";

        await ConciliarAsync(
            mes,
            [Chamando(new FunctionCallContent("1", RegistrarSugestaoFerramenta.NomeRegistrarSugestao, MontarArgumentosSugestao(Marcador, idDespesa))), Concluindo()]);

        ResultadosDevolvidos().Should().Equal("A ferramenta falhou. Siga com as demais transações.");
    }

    /// <summary>
    /// Sem um usuário válido, a listagem lança no servidor, como com o banco fora do ar. O modelo não recebe a falha: há uma
    /// ida só, a que pediu as listagens.
    /// </summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ListagemLancaNoServidor_Deve_FalharSemAMensagemDaExcecao(MesReferencia mes)
    {
        Result<RelatoConciliacao> result = await ConciliarAsync(
            mes,
            [ListandoOutroMes(mes), Concluindo()],
            ambienteServidor: ServidorMcpFixture.AmbienteServidor(_servidor.ConexaoDoContainer, idUsuario: null));

        result.Should().FailWith("A ferramenta listar_transacoes_sem_vinculo do servidor MCP falhou; veja o log do servidor.");
        _enviadas.Should().ContainSingle();
    }

    /// <summary>O servidor que caiu no meio da conversa: da exceção do cliente MCP, a falha só traz o nome do tipo.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ServidorEncerrado_Deve_FalharSemAMensagemDaExcecao(MesReferencia mes)
    {
        FerramentasConciliacao ferramentas = await ObterFerramentasServidorEncerradoAsync();

        Result<RelatoConciliacao> result = await ConciliarComFerramentasAsync(mes, [ListandoOutroMes(mes), Concluindo()], ferramentas);

        result.Should().Fail();
        result.Error.Should().MatchRegex(
            @"^A chamada da ferramenta listar_transacoes_sem_vinculo ao servidor MCP falhou \(\w+\); veja o log do servidor\.$");
        _enviadas.Should().ContainSingle();
    }

    /// <summary>O Ctrl+C durante a chamada ao servidor interrompe a conversa, e não vira falha da ferramenta.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_Cancelado_Deve_PropagarOCancelamento(MesReferencia mes)
    {
        FerramentasConciliacao ferramentas = FerramentasPermitidas.Selecionar(await _servidor.ClienteMcp.ListToolsAsync()).Value;

        Func<Task> conciliar = () => ConciliarComFerramentasAsync(
            mes,
            [ListandoOutroMes(mes), Concluindo()],
            ferramentas,
            new CancellationToken(canceled: true));

        await conciliar.Should().ThrowAsync<OperationCanceledException>();
    }

    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Deve_SomarOUsoDeTodasAsIdas(MesReferencia mes)
    {
        ChatResponse primeiraIda = Chamando(new FunctionCallContent("1", Tools.ConfirmarVinculo, new Dictionary<string, object?>()));
        primeiraIda.Usage = new UsageDetails { InputTokenCount = 10, OutputTokenCount = 1 };
        ChatResponse segundaIda = Concluindo();
        segundaIda.Usage = new UsageDetails { InputTokenCount = 20, OutputTokenCount = 2 };

        Result<RelatoConciliacao> result = await ConciliarAsync(mes, [primeiraIda, segundaIda]);

        result.Should().Succeed().Which.Uso.Should().Be(new UsoTokens(Entrada: 30, Saida: 3));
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
    /// O agente concilia o <paramref name="mes"/> com o modelo seguindo o <paramref name="roteiro"/>. A partida valida as
    /// opções, como no host.
    /// </summary>
    /// <param name="ambienteServidor">O ambiente do servidor que o agente sobe, ou nulo para o do usuário da fixture.</param>
    private async Task<Result<RelatoConciliacao>> ConciliarAsync(
        MesReferencia mes,
        ChatResponse[] roteiro,
        int? maximoIteracoes = null,
        Dictionary<string, string?>? ambienteServidor = null)
    {
        await using ServiceProvider servicos = MontarAgente(MontarModelo(roteiro), maximoIteracoes: maximoIteracoes);
        await servicos.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(CancellationToken.None);

        using AmbienteProcesso ambiente = new(
            ambienteServidor ?? ServidorMcpFixture.AmbienteServidor(_servidor.ConexaoDoContainer, _servidor.Usuario.Id));
        return await servicos.GetRequiredService<AgenteConciliacao>().ConciliarAsync(mes, CancellationToken.None);
    }

    /// <summary>A conversa do agente com as <paramref name="ferramentas"/> de um servidor que o teste iniciou.</summary>
    private async Task<Result<RelatoConciliacao>> ConciliarComFerramentasAsync(
        MesReferencia mes,
        ChatResponse[] roteiro,
        FerramentasConciliacao ferramentas,
        CancellationToken cancellationToken = default)
    {
        await using ServiceProvider servicos = MontarAgente(MontarModelo(roteiro));

        return await servicos
            .GetRequiredService<ConversaConciliacao>()
            .ConciliarAsync(mes, ferramentas, _destinoSugestoes, cancellationToken);
    }

    /// <summary>As ferramentas de um servidor que caiu depois de anunciá-las: toda chamada a elas lança.</summary>
    private async Task<FerramentasConciliacao> ObterFerramentasServidorEncerradoAsync()
    {
        await using McpClient cliente = await ServidorMcpFixture.IniciarClienteMcpAsync(_servidor.ConexaoDoContainer, _servidor.Usuario.Id);
        return FerramentasPermitidas.Selecionar(await cliente.ListToolsAsync()).Value;
    }

    /// <summary>O modelo que segue o <paramref name="roteiro"/> e guarda o que recebeu a cada ida.</summary>
    private IChatClient MontarModelo(ChatResponse[] roteiro)
    {
        IChatClient modelo = Substitute.For<IChatClient>();
        modelo
            .GetResponseAsync(
                Arg.Do<IEnumerable<ChatMessage>>(mensagens => _enviadas.Add(mensagens.ToArray())),
                Arg.Do<ChatOptions?>(opcoes => _opcoesEnviadas.Add(opcoes)),
                Arg.Any<CancellationToken>())
            .Returns(roteiro[0], roteiro[1..]);

        return modelo;
    }

    /// <summary>O modelo lista as duas, sugere a despesa para a transação e conclui, no mês da transação.</summary>
    private static ChatResponse[] MontarRoteiroSugestao(Transacao transacao, Despesa despesa)
    {
        return
        [
            ListandoOutroMes(transacao.Data),
            Chamando(new FunctionCallContent(
                "3",
                RegistrarSugestaoFerramenta.NomeRegistrarSugestao,
                MontarArgumentosSugestao(transacao.Id.Value, despesa.Id.Value))),
            Concluindo(),
        ];
    }

    /// <summary>
    /// O modelo pede as duas listagens do mês anterior ao <paramref name="mes"/> da conciliação: o agente as chama com o
    /// mês da conciliação, senão a transação e a despesa não seriam listadas e o registro seria recusado.
    /// </summary>
    private static ChatResponse ListandoOutroMes(MesReferencia mes)
    {
        MesReferencia outroMes = mes.Anterior();
        Dictionary<string, object?> argumentosOutroMes = new()
        {
            [Tools.Parametros.Mes] = outroMes.Mes,
            [Tools.Parametros.Ano] = outroMes.Ano,
        };

        return Chamando(
            new FunctionCallContent("1", Tools.ListarTransacoesSemVinculo, argumentosOutroMes),
            new FunctionCallContent("2", Tools.ListarDespesasPendentes, argumentosOutroMes));
    }

    /// <summary>
    /// O container do host, com a configuração do <c>appsettings.json</c> dele trocada pela do teste: a DLL do servidor da
    /// fixture e uma chave fictícia, que o modelo roteirizado nunca manda a lugar nenhum.
    /// </summary>
    private ServiceProvider MontarAgente(IChatClient modelo, string? chaveAnthropic = ChaveFicticia, int? maximoIteracoes = null)
    {
        Dictionary<string, string?> configuracao = new()
        {
            [$"{AgenteOptions.Secao}:{nameof(AgenteOptions.Modelo)}"] = "modelo",
            [$"{ServidorMcpOptions.Secao}:{nameof(ServidorMcpOptions.CaminhoDll)}"] = ServidorMcpFixture.DllServidor,
            [$"{AnthropicOptions.Secao}:{nameof(AnthropicOptions.ApiKey)}"] = chaveAnthropic,
        };
        if (maximoIteracoes is int maximo)
            configuracao[$"{AgenteOptions.Secao}:{nameof(AgenteOptions.MaximoIteracoes)}"] = maximo.ToString(CultureInfo.InvariantCulture);

        ServiceCollection servicos = new();
        servicos
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(configuracao).Build())
            .AddAgente()
            .AddSingleton(_destinoSugestoes)
            .Replace(ServiceDescriptor.Singleton(modelo));

        return servicos.BuildServiceProvider();
    }

    /// <summary>A prévia do servidor recusou o par sugerido: o modelo recebe só o código, e o destino, nada.</summary>
    private async Task DeveTerRecusadoSemEntregarAsync()
    {
        JsonNode registro = LerRegistroDevolvido();
        JsonNode.DeepEquals(registro, JsonNode.Parse("""{"aceita":false,"recusa":"VinculoIncompativel"}""")).Should().BeTrue(registro.ToJsonString());
        await _destinoSugestoes.DidNotReceiveWithAnyArgs().EntregarAsync(default!, default);
    }

    /// <summary>Os resultados de ferramenta que voltaram ao modelo, na última ida, que leva a conversa inteira.</summary>
    private IEnumerable<object?> ResultadosDevolvidos()
    {
        return _enviadas[^1]
            .SelectMany(mensagem => mensagem.Contents)
            .OfType<FunctionResultContent>()
            .Select(resultado => resultado.Result);
    }

    private JsonNode LerRegistroDevolvido() => LerRegistrosDevolvidos().Single();

    /// <summary>As respostas das ferramentas locais de registro, as únicas que não vêm do servidor.</summary>
    private JsonNode[] LerRegistrosDevolvidos()
    {
        return ResultadosDevolvidos()
            .Where(resultado => ResultadoFerramentaServidor.Ler(resultado) is null)
            .Select(registro => JsonNode.Parse(registro!.ToString()!)!)
            .ToArray();
    }

    private static void DeveSerPreviaIndisponivel(JsonNode registro)
    {
        JsonNode.DeepEquals(registro, JsonNode.Parse("""{"aceita":false,"recusa":"PreviaIndisponivel"}""")).Should().BeTrue(registro.ToJsonString());
    }

    private static ChatResponse Chamando(params FunctionCallContent[] chamadas) => new(new ChatMessage(ChatRole.Assistant, chamadas.ToList<AIContent>()));

    private static ChatResponse Concluindo() => new(new ChatMessage(ChatRole.Assistant, "Concluído"));

    /// <summary>Os argumentos de uma sugestão de confiança alta, com o <paramref name="idTransacao"/> como o modelo o mandar.</summary>
    private static Dictionary<string, object?> MontarArgumentosSugestao(object idTransacao, Guid idDespesa)
    {
        return new Dictionary<string, object?>
        {
            [Tools.Parametros.IdTransacao] = idTransacao,
            [Tools.Parametros.IdDespesa] = idDespesa,
            ["confianca"] = NivelConfianca.Alta.Name,
            ["criterios"] = new[] { CriterioSugestao.Valor.Name },
            ["motivo"] = "O valor bate.",
        };
    }

    private static Dictionary<string, object?> MontarArgumentosSemSugestao(Transacao transacao, string motivo)
    {
        return new Dictionary<string, object?>
        {
            [Tools.Parametros.IdTransacao] = transacao.Id.Value,
            ["motivo"] = motivo,
        };
    }

    private static IEnumerable<string> Campos(JsonNode? objeto) => objeto!.AsObject().Select(campo => campo.Key);
}
