using AutoFixture;
using ControleFinanceiro.Agente;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Ferramentas;
using ControleFinanceiro.Agente.Options;
using ControleFinanceiro.Agente.Servidor;
using ControleFinanceiro.Agente.Vinculacao;
using ControleFinanceiro.Application;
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
using NSubstitute.ExceptionExtensions;
using System.Globalization;
using System.Text.Json;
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
    private readonly BancoDeTeste _banco;
    private readonly IDestinoSugestoes _destinoSugestoes = Substitute.For<IDestinoSugestoes>();
    private readonly IDestinoVinculos _destinoVinculos = Substitute.For<IDestinoVinculos>();
    private readonly IConfirmacaoVinculo _confirmacaoVinculo = Substitute.For<IConfirmacaoVinculo>();
    private readonly List<ChatMessage[]> _enviadas = [];
    private readonly List<ChatOptions?> _opcoesEnviadas = [];

    public AgenteConciliacaoTests(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
        _vinculo = new VinculoDeTeste(servidor);
        _fatura = new PagamentoFaturaDeTeste(servidor);
        _banco = new BancoDeTeste(servidor);
    }

    public Task InitializeAsync() => _servidor.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ModeloSugereOPar_Deve_EntregarASugestaoAceitaPeloServidor(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);

        Result<RelatoConciliacao> result = await ConciliarAsync(saida.Data, MontarRoteiroSugestao(saida, despesa));

        SugestaoVinculo sugestaoAceita = result.Should().Succeed().Which.Aceitas.Should().ContainSingle().Which;
        sugestaoAceita.IdTransacao.Should().Be(saida.Id);
        sugestaoAceita.IdDespesa.Should().Be(despesa.Id);
        await _destinoSugestoes.Received(1).EntregarAsync(sugestaoAceita, Arg.Any<CancellationToken>());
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

    /// <summary>O mês que a prévia recebe é o da conciliação, e o modelo não tem onde informá-lo.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Deve_OferecerORegistroDaSugestaoSemOMes(MesReferencia mes)
    {
        await ConciliarAsync(mes, [Concluindo()]);

        _opcoesEnviadas.Single()!.Tools!
            .OfType<AIFunction>()
            .Single(ferramenta => ferramenta.Name == RegistrarSugestaoFerramenta.NomeRegistrarSugestao)
            .JsonSchema
            .GetProperty("properties")
            .EnumerateObject()
            .Select(p => p.Name)
            .Should().Equal("idTransacao", "idDespesa", "confianca", "criterios", "motivo", "alternativas");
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

    /// <summary>A alternativa passaria na prévia: a recusa é a do par sugerido, e a alternativa não a encobre.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ServidorRecusaASugeridaComAlternativa_Deve_RecusarSemEntregar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);
        Despesa alternativa = await _vinculo.GravarDespesaAsync(fixture, saida.Data);
        await _vinculo.GravarVinculoDesfeitoAsync(saida, despesa);

        await ConciliarAsync(saida.Data, MontarRoteiroSugestao(saida, despesa, alternativas: alternativa));

        await DeveTerRecusadoSemEntregarAsync();
    }

    /// <summary>O usuário já desfez o vínculo com a segunda alternativa: a sugerida e a primeira passam na prévia.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ServidorRecusaAAlternativa_Deve_RecusarSemEntregar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);
        Despesa alternativaAceita = await _vinculo.GravarDespesaAsync(fixture, saida.Data);
        Despesa alternativaRecusada = await _vinculo.GravarDespesaAsync(fixture, saida.Data);
        await _vinculo.GravarVinculoDesfeitoAsync(saida, alternativaRecusada);

        await ConciliarAsync(saida.Data, MontarRoteiroSugestao(saida, despesa, alternativas: [alternativaAceita, alternativaRecusada]));

        await DeveTerRecusadoSemEntregarAsync(recusa: "AlternativaInvalida");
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

    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_SugestaoAcimaDoLimiar_Deve_GravarOVinculoComORegistro(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarParUnicoAsync(fixture);

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(
            saida.Data,
            MontarRoteiroSugestao(saida, despesa, NivelConfianca.Alta),
            NivelConfianca.Media.Name);

        VinculacaoSugestoes vinculacao = result.Should().Succeed().Which.Vinculacao;
        VinculoAutomaticoGravado vinculo = new(saida.Id, despesa.Id, NivelConfianca.Alta);
        vinculacao.VinculosAutomaticos.Should().Equal(vinculo);
        vinculacao.Pendentes.Should().BeEmpty();
        await _destinoVinculos.Received(1).EntregarAsync(vinculo);
        VinculoAutomatico registro = (await _banco.LerDespesaAsync(despesa)).VinculosAutomaticos.Should().ContainSingle().Which;
        registro.IdTransacao.Should().Be(saida.Id);
        registro.Confianca.Should().Be(NivelConfianca.Alta);
        registro.Criterios.Itens.Should().Equal(CriterioSugestao.AliasExtrato, CriterioSugestao.Valor);
    }

    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_DespesaPrevistaAcimaDoLimiar_Deve_GravarADespesaComOVinculo(Fixture fixture)
    {
        (Transacao saida, DespesaSimples prevista) = await _vinculo.GravarSaidaERecorrenteAsync(fixture);
        await _vinculo.AtribuirAliasAoBeneficiarioAsync(saida, prevista);

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(
            saida.Data,
            MontarRoteiroSugestao(saida, prevista, NivelConfianca.Alta),
            NivelConfianca.Media.Name);

        ResultadoConciliacao resultado = result.Should().Succeed().Which;
        resultado.Relato.Aceitas.Should().ContainSingle().Which.IdDespesa.Should().Be(prevista.Id);
        resultado.Vinculacao.VinculosAutomaticos.Should().Equal(new VinculoAutomaticoGravado(saida.Id, prevista.Id, NivelConfianca.Alta));
        (await _banco.LerDespesaAsync(prevista)).UsaTransacao(saida.Id).Should().BeTrue();
    }

    /// <summary>Com o limiar, o servidor anuncia a ferramenta que grava, e o modelo continua sem ela e sem saber do limiar.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ComLimiar_Deve_MandarAoModeloOMesmoQueSemEle(MesReferencia mes)
    {
        await ConciliarComLimiarAsync(mes, [Concluindo()], limiar: null);
        await ConciliarComLimiarAsync(mes, [Concluindo()], NivelConfianca.Alta.Name);

        _opcoesEnviadas.Should().HaveCount(2);
        _opcoesEnviadas[1]!.Tools!
            .Select(ferramenta => ferramenta.Name)
            .Should().Equal(_opcoesEnviadas[0]!.Tools!.Select(ferramenta => ferramenta.Name));
        _enviadas[1].Select(mensagem => mensagem.Text).Should().Equal(_enviadas[0].Select(mensagem => mensagem.Text));
    }

    /// <summary>O modo de avaliação vence a flag que o agente liga: o servidor sobe sem a ferramenta, como o publicado antes dela.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ServidorSemAFerramentaQueGrava_Deve_FalharSemChamarOModelo(MesReferencia mes)
    {
        Dictionary<string, string?> ambienteServidor = ServidorMcpFixture.AmbienteServidor(_servidor.ConexaoDoContainer, _servidor.Usuario.Id);
        ambienteServidor[Features.ObterVariavelAmbiente(Features.ModoAvaliacao)] = bool.TrueString;

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(
            mes,
            [Concluindo()],
            NivelConfianca.Alta.Name,
            ambienteServidor: ambienteServidor);

        result.Should().FailWith("O servidor MCP não anuncia a ferramenta vincular_automaticamente. Publique o servidor com pwsh scripts/PublicarMcp.ps1.");
        _enviadas.Should().BeEmpty();
    }

    /// <summary>O modo de avaliação não anuncia as ferramentas que confirmam. Sem limiar, só a da confirmação faz falta.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_SemLimiarEServidorSemAConfirmacao_Deve_FalharSemChamarOModelo(MesReferencia mes)
    {
        Dictionary<string, string?> ambienteServidor = ServidorMcpFixture.AmbienteServidor(_servidor.ConexaoDoContainer, _servidor.Usuario.Id);
        ambienteServidor[Features.ObterVariavelAmbiente(Features.ModoAvaliacao)] = bool.TrueString;

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(mes, [Concluindo()], limiar: null, ambienteServidor: ambienteServidor);

        result.Should().FailWith("O servidor MCP não anuncia a ferramenta confirmar_vinculo. Publique o servidor com pwsh scripts/PublicarMcp.ps1.");
        _enviadas.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_SugestaoAbaixoDoLimiar_Deve_DeixarPendenteSemGravar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarParUnicoAsync(fixture);

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(
            saida.Data,
            MontarRoteiroSugestao(saida, despesa, NivelConfianca.Media),
            NivelConfianca.Alta.Name);

        await DeveTerFicadoPendenteAsync(result, saida, despesa);
    }

    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_SemLimiar_Deve_DeixarPendenteSemGravar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarParUnicoAsync(fixture);

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(saida.Data, MontarRoteiroSugestao(saida, despesa), limiar: null);

        await DeveTerFicadoPendenteAsync(result, saida, despesa);
    }

    /// <summary>O par é único e a confiança é alta: só a alternativa impede a gravação.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_SugestaoComAlternativaAcimaDoLimiar_Deve_DeixarPendenteSemGravar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarParUnicoAsync(fixture);
        Despesa alternativa = await _vinculo.GravarDespesaAsync(fixture, saida.Data);

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(
            saida.Data,
            MontarRoteiroSugestao(saida, despesa, NivelConfianca.Alta, alternativa),
            NivelConfianca.Media.Name);

        await DeveTerFicadoPendenteAsync(result, saida, despesa);
        result.Value.Relato.Aceitas.Should().ContainSingle().Which.Alternativas.Should().Equal(alternativa.Id);
    }

    /// <summary>O limiar está desligado: a pergunta não depende dele. O vínculo fica sem registro, porque quem decidiu foi o usuário.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_UsuarioEscolheAAlternativa_Deve_GravarSoElaSemRegistroAutomatico(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);
        Despesa alternativa = await _vinculo.GravarDespesaAsync(fixture, saida.Data);
        List<OpcaoVinculo[]> perguntas = ResponderPerguntas(opcoes => opcoes[1]);

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(
            saida.Data,
            MontarRoteiroSugestao(saida, despesa, alternativas: alternativa),
            limiar: null);

        OpcaoVinculo[] opcoes = perguntas.Should().ContainSingle().Which;
        opcoes.Select(opcao => opcao.IdDespesa).Should().Equal(despesa.Id, alternativa.Id);
        opcoes[0].Resumo.Should().Contain($"\"{despesa.Descricao}\"");
        opcoes[1].Resumo.Should().Contain($"\"{alternativa.Descricao}\"");
        VinculacaoSugestoes vinculacao = result.Should().Succeed().Which.Vinculacao;
        VinculoEscolhidoGravado vinculo = new(saida.Id, alternativa.Id);
        vinculacao.VinculosEscolhidos.Should().Equal(vinculo);
        vinculacao.Pendentes.Should().BeEmpty();
        await _destinoVinculos.Received(1).EntregarAsync(vinculo);
        Despesa despesaVinculada = await _banco.LerDespesaAsync(alternativa);
        despesaVinculada.UsaTransacao(saida.Id).Should().BeTrue();
        despesaVinculada.VinculoEhAutomatico(saida.Id).Should().BeFalse();
        await DeveContinuarSemVinculoAsync(despesa, saida);
    }

    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_UsuarioNaoEscolhe_Deve_DeixarPendenteSemGravar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);
        List<OpcaoVinculo[]> perguntas = ResponderPerguntas(_ => Maybe<OpcaoVinculo>.None);

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(saida.Data, MontarRoteiroSugestao(saida, despesa), limiar: null);

        perguntas.Should().ContainSingle();
        await DeveTerFicadoPendenteAsync(result, saida, despesa);
    }

    /// <summary>A entrada redirecionada: ninguém responderia, e a pergunta prenderia o script que chamou o agente.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_SemTerminal_Deve_DeixarPendenteSemPerguntar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);
        List<OpcaoVinculo[]> perguntas = ResponderPerguntas(opcoes => opcoes[0]);
        _confirmacaoVinculo.PodePerguntar.Returns(false);

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(saida.Data, MontarRoteiroSugestao(saida, despesa), limiar: null);

        perguntas.Should().BeEmpty();
        await DeveTerFicadoPendenteAsync(result, saida, despesa);
    }

    /// <summary>Com o limiar, só a sugestão que o servidor recusou gravar sozinho vai à pergunta.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_UmaGravadaSemPerguntar_Deve_PerguntarApenasAOutra(MesReferencia mes, Fixture fixture)
    {
        (Transacao[] saidas, Despesa[] despesas) = await GravarDuasSaidasEDespesasAsync(fixture, mes);
        await _vinculo.AtribuirAliasAoBeneficiarioAsync(saidas[1], despesas[1]);
        List<OpcaoVinculo[]> perguntas = ResponderPerguntas(opcoes => opcoes[0]);

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(mes, MontarRoteiroDuasSugestoes(mes, saidas, despesas), NivelConfianca.Alta.Name);

        perguntas.Should().ContainSingle().Which.Select(opcao => opcao.IdDespesa).Should().Equal(despesas[0].Id);
        VinculacaoSugestoes vinculacao = result.Should().Succeed().Which.Vinculacao;
        vinculacao.VinculosAutomaticos.Should().ContainSingle().Which.IdTransacao.Should().Be(saidas[1].Id);
        vinculacao.VinculosEscolhidos.Should().Equal(new VinculoEscolhidoGravado(saidas[0].Id, despesas[0].Id));
        vinculacao.Pendentes.Should().BeEmpty();
    }

    /// <summary>
    /// A primeira resposta ocupa a única despesa da segunda sugestão: a prévia refeita na hora da pergunta a tira, e não
    /// sobra o que perguntar.
    /// </summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_RespostaOcupaADespesaDaSeguinte_Deve_DeixarASeguintePendenteSemPerguntar(MesReferencia mes, Fixture fixture)
    {
        (Transacao[] saidas, Despesa[] despesas) = await GravarDuasSaidasEDespesasAsync(fixture, mes);
        List<OpcaoVinculo[]> perguntas = ResponderPerguntas(opcoes => opcoes[1]);

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(
            mes,
            MontarRoteiroDuasSugestoes(mes, saidas, despesas, alternativaPrimeira: despesas[1]),
            limiar: null);

        perguntas.Should().ContainSingle();
        VinculacaoSugestoes vinculacao = result.Should().Succeed().Which.Vinculacao;
        vinculacao.VinculosEscolhidos.Should().Equal(new VinculoEscolhidoGravado(saidas[0].Id, despesas[1].Id));
        SugestaoPendente pendente = vinculacao.Pendentes.Should().ContainSingle().Which;
        pendente.Sugestao.IdTransacao.Should().Be(saidas[1].Id);
        pendente.Falha.Should().Be("A ferramenta prever_vinculo do servidor MCP devolveu erro: A despesa já foi paga por outra saída.");
    }

    /// <summary>A primeira resposta ocupa a despesa sugerida na segunda, que ainda tem a alternativa a perguntar.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_RespostaOcupaASugeridaDaSeguinte_Deve_PerguntarApenasAAlternativa(MesReferencia mes, Fixture fixture)
    {
        (Transacao[] saidas, Despesa[] despesas) = await GravarDuasSaidasEDespesasAsync(fixture, mes);
        Despesa alternativaLivre = await _vinculo.GravarDespesaAsync(fixture, saidas[1].Data);
        List<OpcaoVinculo[]> perguntas = ResponderPerguntas(opcoes => opcoes[^1]);

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(
            mes,
            MontarRoteiroDuasSugestoes(mes, saidas, despesas, alternativaPrimeira: despesas[1], alternativaSegunda: alternativaLivre),
            limiar: null);

        perguntas.Should().HaveCount(2);
        perguntas[1].Select(opcao => opcao.IdDespesa).Should().Equal(alternativaLivre.Id);
        VinculacaoSugestoes vinculacao = result.Should().Succeed().Which.Vinculacao;
        vinculacao.VinculosEscolhidos.Should().Equal(
            new VinculoEscolhidoGravado(saidas[0].Id, despesas[1].Id),
            new VinculoEscolhidoGravado(saidas[1].Id, alternativaLivre.Id));
        vinculacao.Pendentes.Should().BeEmpty();
    }

    /// <summary>
    /// O servidor recusou gravar as duas sozinho. A que o usuário não quis segue com o motivo dessa recusa, e não impede a
    /// pergunta seguinte.
    /// </summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_UsuarioNaoEscolheAPrimeira_Deve_PerguntarASegunda(MesReferencia mes, Fixture fixture)
    {
        (Transacao[] saidas, Despesa[] despesas) = await GravarDuasSaidasEDespesasAsync(fixture, mes);
        List<OpcaoVinculo[]> perguntas = ResponderPerguntas(
            opcoes => opcoes[0].IdDespesa == despesas[0].Id ? Maybe<OpcaoVinculo>.None : opcoes[0]);

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(mes, MontarRoteiroDuasSugestoes(mes, saidas, despesas), NivelConfianca.Alta.Name);

        perguntas.Select(opcoes => opcoes.Single().IdDespesa).Should().Equal(despesas[0].Id, despesas[1].Id);
        VinculacaoSugestoes vinculacao = result.Should().Succeed().Which.Vinculacao;
        vinculacao.VinculosEscolhidos.Should().Equal(new VinculoEscolhidoGravado(saidas[1].Id, despesas[1].Id));
        SugestaoPendente pendente = vinculacao.Pendentes.Should().ContainSingle().Which;
        pendente.Sugestao.IdTransacao.Should().Be(saidas[0].Id);
        pendente.Falha.Should().StartWith("A ferramenta vincular_automaticamente do servidor MCP devolveu erro: O texto da transação não identifica o beneficiário");
    }

    /// <summary>Enquanto a primeira pergunta espera, o usuário vincula a saída dela a outra despesa por outro cliente.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ServidorRecusaAPrimeiraConfirmacao_Deve_PerguntarASegunda(MesReferencia mes, Fixture fixture)
    {
        (Transacao[] saidas, Despesa[] despesas) = await GravarDuasSaidasEDespesasAsync(fixture, mes);
        Despesa despesaVinculadaAntes = await _vinculo.GravarDespesaAsync(fixture, saidas[0].Data);
        _confirmacaoVinculo.PodePerguntar.Returns(true);
        _confirmacaoVinculo.EscolherAsync(default!, default).ReturnsForAnyArgs(async chamada =>
        {
            OpcaoVinculo opcao = chamada.Arg<IReadOnlyList<OpcaoVinculo>>()[0];
            if (opcao.IdDespesa == despesas[0].Id)
                await _vinculo.GravarVinculoAsync(saidas[0], despesaVinculadaAntes);

            return Maybe.From(opcao);
        });

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(mes, MontarRoteiroDuasSugestoes(mes, saidas, despesas), limiar: null);

        VinculacaoSugestoes vinculacao = result.Should().Succeed().Which.Vinculacao;
        vinculacao.VinculosEscolhidos.Should().Equal(new VinculoEscolhidoGravado(saidas[1].Id, despesas[1].Id));
        vinculacao.Pendentes.Should().ContainSingle().Which.Sugestao.IdTransacao.Should().Be(saidas[0].Id);
    }

    /// <summary>O vínculo da primeira resposta já saiu quando a segunda pergunta aparece: interrompê-la não o esconde.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_DuasPerguntas_Deve_EntregarOPrimeiroVinculoAntesDaSegunda(MesReferencia mes, Fixture fixture)
    {
        (Transacao[] saidas, Despesa[] despesas) = await GravarDuasSaidasEDespesasAsync(fixture, mes);
        List<int> entreguesNaPergunta = [];
        ResponderPerguntas(opcoes =>
        {
            entreguesNaPergunta.Add(_destinoVinculos.ReceivedCalls().Count());
            return opcoes[0];
        });

        await ConciliarComLimiarAsync(mes, MontarRoteiroDuasSugestoes(mes, saidas, despesas), limiar: null);

        entreguesNaPergunta.Should().Equal(0, 1);
    }

    /// <summary>O Ctrl+C na única pergunta: a leitura interrompida não escolhe nada, e a conciliação não termina como sucesso.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_CanceladoNaPergunta_Deve_CancelarSemGravar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);
        using CancellationTokenSource cancelamento = new();
        ResponderPerguntas(_ =>
        {
            cancelamento.Cancel();
            return Maybe<OpcaoVinculo>.None;
        });

        Func<Task> conciliar = () => ConciliarComLimiarAsync(
            saida.Data,
            MontarRoteiroSugestao(saida, despesa),
            limiar: null,
            cancellationToken: cancelamento.Token);

        await conciliar.Should().ThrowAsync<OperationCanceledException>();
        await DeveContinuarSemVinculoAsync(despesa, saida);
    }

    /// <summary>
    /// A prévia da sugerida vai a um servidor que caiu, e a da alternativa responde: perguntar só pela alternativa esconderia
    /// a sugerida do usuário.
    /// </summary>
    [Theory, DomainAutoData]
    public async Task ConfirmarAsync_Quando_ServidorFalhaNaPreviaDeUmaOpcao_Deve_DeixarPendenteSemPerguntar(SugestaoVinculo modelo, Fixture fixture)
    {
        AIFunction previaEncerrada = (await ObterFerramentasServidorEncerradoAsync()).PreverVinculo;

        await DeveDeixarPendenteSemPerguntarAsync(
            modelo,
            fixture,
            previaEncerrada,
            falha: "A chamada da ferramenta prever_vinculo ao servidor MCP falhou");
    }

    /// <summary>O que o cliente MCP entrega quando a prévia lança no servidor, como com o banco fora do ar.</summary>
    [Theory, DomainAutoData]
    public async Task ConfirmarAsync_Quando_PreviaDeUmaOpcaoLancaNoServidor_Deve_DeixarPendenteSemPerguntar(SugestaoVinculo modelo, Fixture fixture)
    {
        AIFunction previaSemResposta = AIFunctionFactory.Create(
            () => JsonElement.Parse("""{ "content": [{ "type": "text", "text": "An error occurred." }], "isError": true }"""));

        await DeveDeixarPendenteSemPerguntarAsync(
            modelo,
            fixture,
            previaSemResposta,
            falha: "A ferramenta prever_vinculo do servidor MCP falhou; veja o log do servidor.");
    }

    /// <summary>Enquanto a pergunta espera, o usuário vincula a saída a outra despesa por outro cliente.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ServidorRecusaAConfirmacao_Deve_DeixarPendenteComAFalha(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);
        Despesa despesaVinculadaAntes = await _vinculo.GravarDespesaAsync(fixture, saida.Data);
        _confirmacaoVinculo.PodePerguntar.Returns(true);
        _confirmacaoVinculo.EscolherAsync(default!, default).ReturnsForAnyArgs(async chamada =>
        {
            await _vinculo.GravarVinculoAsync(saida, despesaVinculadaAntes);
            return Maybe.From(chamada.Arg<IReadOnlyList<OpcaoVinculo>>()[0]);
        });

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(saida.Data, MontarRoteiroSugestao(saida, despesa), limiar: null);

        VinculacaoSugestoes vinculacao = result.Should().Succeed().Which.Vinculacao;
        vinculacao.VinculosEscolhidos.Should().BeEmpty();
        vinculacao.Pendentes.Should().ContainSingle().Which.Falha.Should().Be(
            "A ferramenta confirmar_vinculo do servidor MCP devolveu erro: A transação já paga ou cobra uma despesa, e cada transação é vinculada a uma só.");
        await DeveContinuarSemVinculoAsync(despesa, saida);
    }

    /// <summary>A sugestão foi aceita antes de a conversa passar do máximo de idas: mesmo assim, nada é gravado.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ConversaFalhaDepoisDaSugestao_Deve_NaoGravar(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarParUnicoAsync(fixture);

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(
            saida.Data,
            MontarRoteiroSugestao(saida, despesa),
            NivelConfianca.Alta.Name,
            maximoIteracoes: 2);

        result.Should().Fail();
        await _destinoSugestoes.ReceivedWithAnyArgs(1).EntregarAsync(default!, default);
        await DeveContinuarSemVinculoAsync(despesa, saida);
    }

    /// <summary>A primeira sugestão não passa da trava do servidor, porque o texto da saída não identifica o beneficiário.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_ServidorRecusaUmaGravacao_Deve_DeixalaPendenteEGravarAOutra(MesReferencia mes, Fixture fixture)
    {
        (Transacao[] saidas, Despesa[] despesas) = await GravarDuasSaidasEDespesasAsync(fixture, mes);
        (Despesa despesaRecusada, Despesa despesaGravada) = (despesas[0], despesas[1]);
        await _vinculo.AtribuirAliasAoBeneficiarioAsync(saidas[1], despesaGravada);

        Result<ResultadoConciliacao> result = await ConciliarComLimiarAsync(mes, MontarRoteiroDuasSugestoes(mes, saidas, despesas), NivelConfianca.Alta.Name);

        VinculacaoSugestoes vinculacao = result.Should().Succeed().Which.Vinculacao;
        vinculacao.VinculosAutomaticos.Should().ContainSingle().Which.IdTransacao.Should().Be(saidas[1].Id);
        SugestaoPendente pendente = vinculacao.Pendentes.Should().ContainSingle().Which;
        pendente.Sugestao.IdTransacao.Should().Be(saidas[0].Id);
        pendente.Falha.Should().StartWith("A ferramenta vincular_automaticamente do servidor MCP devolveu erro: O texto da transação não identifica o beneficiário");
        await DeveContinuarSemVinculoAsync(despesaRecusada, saidas[0]);
        (await _banco.LerDespesaAsync(despesaGravada)).VinculoEhAutomatico(saidas[1].Id).Should().BeTrue();
    }

    /// <summary>O destino falha na primeira entrega: ela só vem antes da segunda gravação se cada vínculo é entregue assim que gravado.</summary>
    [Theory, DomainAutoData]
    public async Task ConciliarAsync_Quando_EntregaDoPrimeiroVinculoFalha_Deve_NaoGravarOSegundo(MesReferencia mes, Fixture fixture)
    {
        (Transacao[] saidas, Despesa[] despesas) = await GravarDuasSaidasEDespesasAsync(fixture, mes);
        await _vinculo.AtribuirAliasAoBeneficiarioAsync(saidas[0], despesas[0]);
        await _vinculo.AtribuirAliasAoBeneficiarioAsync(saidas[1], despesas[1]);
        _destinoVinculos.EntregarAsync(Arg.Any<VinculoAutomaticoGravado>()).ThrowsAsync<IOException>();

        Func<Task> conciliar = () => ConciliarComLimiarAsync(mes, MontarRoteiroDuasSugestoes(mes, saidas, despesas), NivelConfianca.Alta.Name);

        await conciliar.Should().ThrowExactlyAsync<IOException>();
        (await _banco.LerDespesaAsync(despesas[0])).VinculoEhAutomatico(saidas[0].Id).Should().BeTrue();
        await DeveContinuarSemVinculoAsync(despesas[1], saidas[1]);
    }

    /// <summary>O servidor caiu depois da conversa: cada gravação falha sem lançar, e todas ficam pendentes.</summary>
    [Theory, DomainAutoData]
    public async Task VincularAsync_Quando_ServidorEncerrado_Deve_DeixarTodasPendentesComAFalha(MesReferencia mes, Fixture fixture)
    {
        fixture.Inject(NivelConfianca.Alta);
        SugestaoVinculo[] sugestoes = fixture.CreateMany<SugestaoVinculo>().ToArray();
        FerramentasVinculacao ferramentas;
        await using (McpClient cliente = await _servidor.IniciarClienteComFeaturesAsync(Features.VinculoAutomatico))
            ferramentas = new FerramentasVinculacao(FerramentasPermitidas.SelecionarVinculoAutomatico(await cliente.ListToolsAsync()).Value);

        VinculacaoSugestoes vinculacao = await new VinculadorSugestoes(_destinoVinculos)
            .VincularAsync(mes, sugestoes, NivelConfianca.Alta, ferramentas, CancellationToken.None);

        vinculacao.VinculosAutomaticos.Should().BeEmpty();
        vinculacao.Pendentes.Select(pendente => pendente.Sugestao).Should().Equal(sugestoes);
        vinculacao.Pendentes.Should().AllSatisfy(pendente => pendente.Falha.Should().MatchRegex(
            @"^A chamada da ferramenta vincular_automaticamente ao servidor MCP falhou \(\w+\); veja o log do servidor\.$"));
        await _destinoVinculos.DidNotReceive().EntregarAsync(Arg.Any<VinculoAutomaticoGravado>());
    }

    /// <summary>Sem limiar, o agente não liga a flag, e o servidor que ele sobe nem tem a ferramenta que grava.</summary>
    [Fact]
    public async Task ConectarAsync_Deve_SubirOServidorSemAFerramentaQueGrava()
    {
        await using ServiceProvider servicos = MontarAgente(Substitute.For<IChatClient>());
        using AmbienteProcesso ambiente = new(ServidorMcpFixture.AmbienteServidor(_servidor.ConexaoDoContainer, _servidor.Usuario.Id));

        await using McpClient cliente = await servicos.GetRequiredService<ServidorConciliacao>().ConectarAsync(CancellationToken.None);

        (await cliente.ListToolsAsync()).Select(ferramenta => ferramenta.Name).Should().NotContain(Tools.VincularAutomaticamente);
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

    /// <summary>Duas saídas da conta, com textos diferentes, e duas despesas Pix pendentes no mês delas.</summary>
    private async Task<(Transacao[] Saidas, Despesa[] Despesas)> GravarDuasSaidasEDespesasAsync(Fixture fixture, MesReferencia mes)
    {
        Despesa[] despesas = [await _vinculo.GravarDespesaAsync(fixture, mes), await _vinculo.GravarDespesaAsync(fixture, mes)];
        IReadOnlyList<TransacaoConta> saidas = await _vinculo.GravarExtratoAsync(
            fixture,
            [
                fixture.Create<LancamentoConta>().NaContaComValor(mes.Inicio, valor: -100m),
                fixture.Create<LancamentoConta>().NaContaComValor(mes.Inicio, valor: -200m),
            ]);

        return (saidas.ToArray<Transacao>(), despesas);
    }

    /// <summary>
    /// A saída e a despesa do mesmo mês, com o texto da saída identificando o beneficiário: o par que o servidor vincula sem
    /// perguntar.
    /// </summary>
    private async Task<(Transacao Saida, Despesa Despesa)> GravarParUnicoAsync(Fixture fixture)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);
        await _vinculo.AtribuirAliasAoBeneficiarioAsync(saida, despesa);
        return (saida, despesa);
    }

    /// <summary>O usuário está no terminal e responde a cada pergunta com o <paramref name="escolher"/>.</summary>
    /// <returns>As opções de cada pergunta, à medida que são feitas.</returns>
    private List<OpcaoVinculo[]> ResponderPerguntas(Func<IReadOnlyList<OpcaoVinculo>, Maybe<OpcaoVinculo>> escolher)
    {
        List<OpcaoVinculo[]> perguntas = [];
        _confirmacaoVinculo.PodePerguntar.Returns(true);
        _confirmacaoVinculo.EscolherAsync(default!, default).ReturnsForAnyArgs(chamada =>
        {
            IReadOnlyList<OpcaoVinculo> opcoes = chamada.Arg<IReadOnlyList<OpcaoVinculo>>();
            perguntas.Add(opcoes.ToArray());
            return escolher(opcoes);
        });

        return perguntas;
    }

    /// <summary>O relato da conversa de uma conciliação sem limiar.</summary>
    /// <param name="ambienteServidor">O ambiente do servidor que o agente sobe, ou nulo para o do usuário da fixture.</param>
    private Task<Result<RelatoConciliacao>> ConciliarAsync(
        MesReferencia mes,
        ChatResponse[] roteiro,
        int? maximoIteracoes = null,
        Dictionary<string, string?>? ambienteServidor = null)
    {
        return ConciliarComLimiarAsync(mes, roteiro, limiar: null, maximoIteracoes, ambienteServidor).Map(resultado => resultado.Relato);
    }

    /// <summary>
    /// O agente concilia o <paramref name="mes"/> com o modelo seguindo o <paramref name="roteiro"/>. A partida valida as
    /// opções, como no host.
    /// </summary>
    /// <param name="ambienteServidor">O ambiente do servidor que o agente sobe, ou nulo para o do usuário da fixture.</param>
    private async Task<Result<ResultadoConciliacao>> ConciliarComLimiarAsync(
        MesReferencia mes,
        ChatResponse[] roteiro,
        string? limiar,
        int? maximoIteracoes = null,
        Dictionary<string, string?>? ambienteServidor = null,
        CancellationToken cancellationToken = default)
    {
        await using ServiceProvider servicos = MontarAgente(MontarModelo(roteiro), maximoIteracoes: maximoIteracoes, limiar: limiar);
        await servicos.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(CancellationToken.None);

        using AmbienteProcesso ambiente = new(
            ambienteServidor ?? ServidorMcpFixture.AmbienteServidor(_servidor.ConexaoDoContainer, _servidor.Usuario.Id));
        return await servicos.GetRequiredService<AgenteConciliacao>().ConciliarAsync(mes, cancellationToken);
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
    private static ChatResponse[] MontarRoteiroSugestao(
        Transacao transacao,
        Despesa despesa,
        NivelConfianca? confianca = null,
        params Despesa[] alternativas)
    {
        Dictionary<string, object?> argumentos = MontarArgumentosSugestao(transacao.Id.Value, despesa.Id.Value, confianca);
        IndicarAlternativas(argumentos, alternativas);

        return
        [
            ListandoOutroMes(transacao.Data),
            Chamando(new FunctionCallContent("3", RegistrarSugestaoFerramenta.NomeRegistrarSugestao, argumentos)),
            Concluindo(),
        ];
    }

    /// <summary>O modelo lista as duas, sugere para cada saída a despesa da mesma posição, com confiança alta, e conclui.</summary>
    private static ChatResponse[] MontarRoteiroDuasSugestoes(
        MesReferencia mes,
        Transacao[] saidas,
        Despesa[] despesas,
        Despesa? alternativaPrimeira = null,
        Despesa? alternativaSegunda = null)
    {
        Dictionary<string, object?> argumentosPrimeira = MontarArgumentosSugestao(saidas[0].Id.Value, despesas[0].Id.Value);
        IndicarAlternativas(argumentosPrimeira, alternativaPrimeira);
        Dictionary<string, object?> argumentosSegunda = MontarArgumentosSugestao(saidas[1].Id.Value, despesas[1].Id.Value);
        IndicarAlternativas(argumentosSegunda, alternativaSegunda);

        return
        [
            ListandoOutroMes(mes),
            Chamando(
                new FunctionCallContent("3", RegistrarSugestaoFerramenta.NomeRegistrarSugestao, argumentosPrimeira),
                new FunctionCallContent("4", RegistrarSugestaoFerramenta.NomeRegistrarSugestao, argumentosSegunda)),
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
    private ServiceProvider MontarAgente(IChatClient modelo, string? chaveAnthropic = ChaveFicticia, int? maximoIteracoes = null, string? limiar = null)
    {
        Dictionary<string, string?> configuracao = new()
        {
            [$"{AgenteOptions.Secao}:{nameof(AgenteOptions.Modelo)}"] = "modelo",
            [$"{AgenteOptions.Secao}:{nameof(AgenteOptions.LimiarVinculoAutomatico)}"] = limiar,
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
            .AddSingleton(_destinoVinculos)
            .AddSingleton(_confirmacaoVinculo)
            .Replace(ServiceDescriptor.Singleton(modelo));

        return servicos.BuildServiceProvider();
    }

    /// <summary>A prévia do servidor recusou o par sugerido: o modelo recebe só o código, e o destino, nada.</summary>
    private async Task DeveTerRecusadoSemEntregarAsync(string recusa = "VinculoIncompativel")
    {
        JsonNode registro = LerRegistroDevolvido();
        JsonNode.DeepEquals(registro, JsonNode.Parse($$"""{"aceita":false,"recusa":"{{recusa}}"}""")).Should().BeTrue(registro.ToJsonString());
        await _destinoSugestoes.DidNotReceiveWithAnyArgs().EntregarAsync(default!, default);
    }

    /// <summary>A única sugestão ficou pendente sem que se tentasse gravá-la, e a despesa segue sem vínculo.</summary>
    private async Task DeveTerFicadoPendenteAsync(Result<ResultadoConciliacao> result, Transacao saida, Despesa despesa)
    {
        VinculacaoSugestoes vinculacao = result.Should().Succeed().Which.Vinculacao;
        vinculacao.VinculosAutomaticos.Should().BeEmpty();
        SugestaoPendente pendente = vinculacao.Pendentes.Should().ContainSingle().Which;
        pendente.Sugestao.IdTransacao.Should().Be(saida.Id);
        pendente.Falha.Should().BeNull();
        await DeveContinuarSemVinculoAsync(despesa, saida);
    }

    /// <summary>A prévia da sugerida vai à <paramref name="previaComFalha"/>, e a da alternativa, ao servidor da fixture.</summary>
    private async Task DeveDeixarPendenteSemPerguntarAsync(SugestaoVinculo modelo, Fixture fixture, AIFunction previaComFalha, string falha)
    {
        (Transacao saida, Despesa despesa) = await GravarSaidaEDespesaMesmoMesAsync(fixture);
        Despesa alternativa = await _vinculo.GravarDespesaAsync(fixture, saida.Data);
        SugestaoVinculo sugestao = SugestaoVinculo
            .Criar(saida.Id, despesa.Id, modelo.Confianca, modelo.Criterios, modelo.Motivo, [alternativa.Id])
            .Value;
        IList<McpClientTool> anunciadas = await _servidor.ClienteMcp.ListToolsAsync();
        PreviaComFalha previa = new(
            FerramentasPermitidas.Selecionar(anunciadas).Value.PreverVinculo,
            previaComFalha,
            despesa.Id);
        List<OpcaoVinculo[]> perguntas = ResponderPerguntas(opcoes => opcoes[0]);
        await using ServiceProvider servicos = MontarAgente(MontarModelo([Concluindo()]));

        VinculacaoSugestoes vinculacao = await servicos.GetRequiredService<ConfirmadorSugestoes>().ConfirmarAsync(
            saida.Data,
            VinculacaoSugestoes.DeixarPendentes([sugestao]),
            new FerramentasConfirmacao(previa, FerramentasPermitidas.SelecionarConfirmacaoVinculo(anunciadas).Value),
            CancellationToken.None);

        perguntas.Should().BeEmpty();
        vinculacao.VinculosEscolhidos.Should().BeEmpty();
        vinculacao.Pendentes.Should().ContainSingle().Which.Falha.Should().StartWith(falha);
    }

    private async Task DeveContinuarSemVinculoAsync(Despesa despesa, Transacao saida)
    {
        (await _banco.LerDespesaAsync(despesa)).UsaTransacao(saida.Id).Should().BeFalse();
        await _destinoVinculos.DidNotReceive().EntregarAsync(Arg.Is<VinculoAutomaticoGravado>(vinculo => vinculo.IdDespesa == despesa.Id));
        await _destinoVinculos.DidNotReceive().EntregarAsync(Arg.Is<VinculoEscolhidoGravado>(vinculo => vinculo.IdDespesa == despesa.Id));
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

    /// <summary>Os argumentos de uma sugestão, com o <paramref name="idTransacao"/> como o modelo o mandar.</summary>
    /// <param name="confianca">A confiança da sugestão, ou nulo para a alta.</param>
    private static Dictionary<string, object?> MontarArgumentosSugestao(object idTransacao, Guid idDespesa, NivelConfianca? confianca = null)
    {
        return new Dictionary<string, object?>
        {
            [Tools.Parametros.IdTransacao] = idTransacao,
            [Tools.Parametros.IdDespesa] = idDespesa,
            ["confianca"] = (confianca ?? NivelConfianca.Alta).Name,
            ["criterios"] = new[] { CriterioSugestao.AliasExtrato.Name, CriterioSugestao.Valor.Name },
            ["motivo"] = "O valor bate.",
        };
    }

    /// <summary>Sem nenhuma, o modelo omite o parâmetro.</summary>
    private static void IndicarAlternativas(Dictionary<string, object?> argumentos, params Despesa?[] alternativas)
    {
        Guid[] ids = alternativas.OfType<Despesa>().Select(alternativa => alternativa.Id.Value).ToArray();
        if (ids.Length > 0)
            argumentos["alternativas"] = ids;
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

    /// <summary>A prévia do servidor da fixture, menos a de uma despesa, que vai a outra função, que falha.</summary>
    private sealed class PreviaComFalha : DelegatingAIFunction
    {
        private readonly AIFunction _previaComFalha;
        private readonly IdDespesa _idDespesaComFalha;

        public PreviaComFalha(AIFunction previa, AIFunction previaComFalha, IdDespesa idDespesaComFalha) : base(previa)
        {
            _previaComFalha = previaComFalha;
            _idDespesaComFalha = idDespesaComFalha;
        }

        protected override ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            return arguments[Tools.Parametros.IdDespesa]!.Equals(_idDespesaComFalha.Value)
                ? _previaComFalha.InvokeAsync(arguments, cancellationToken)
                : base.InvokeCoreAsync(arguments, cancellationToken);
        }
    }
}
