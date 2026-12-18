extern alias worker;

using ControleFinanceiro.Application;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Infrastructure.Persistence.Outbox;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using OpenTelemetry.Trace;
using System.Collections.Concurrent;
using System.Diagnostics;
using worker::ControleFinanceiro.Worker;

namespace ControleFinanceiro.WebApi.Tests.Eventos;

/// <summary>
/// O processamento das mensagens que a importação da fatura grava no outbox, pelo container do worker. A fatura
/// gera uma mensagem por cartão.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class ProcessamentoOutboxTests : IAsyncLifetime
{
    private const int FalhasMaximas = ProcessamentoOutboxExtensions.FalhasMaximas;
    private const int QuantidadeMensagensFatura = FaturaDeTeste.QuantidadeCartoes;
    private const string TipoMensagemFatura = "fatura-cartao-importada";

    /// <summary>O timeout de comando que faz falhar logo o comando que espera um bloqueio.</summary>
    private static readonly TimeSpan _timeoutComandoCurto = TimeSpan.FromSeconds(1);

    /// <summary>Quanto o worker roda, travado na parcela, antes de o teste o desligar.</summary>
    private static readonly TimeSpan _esperaAntesDesligar = TimeSpan.FromMilliseconds(500);

    /// <summary>Quanto o teste espera o laço do worker processar as mensagens.</summary>
    private static readonly TimeSpan _prazoWorker = TimeSpan.FromSeconds(10);

    /// <summary>De quanto em quanto tempo o teste confere as mensagens enquanto espera o worker.</summary>
    private static readonly TimeSpan _intervaloConferencia = TimeSpan.FromMilliseconds(100);

    private readonly ApiComPostgresFixture _api;

    public ProcessamentoOutboxTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task ProcessarProxima_Quando_FaturaImportada_Deve_CobrarAParcela(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await ImportarFaturaAsync(cadastro, fatura);
        Transacao transacao = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);

        await using AsyncServiceScope escopo = _api.ServicosWorker.CreateAsyncScope();
        Result<bool> processamento = await escopo.ServiceProvider
            .GetRequiredService<ProcessadorOutbox>()
            .ProcessarProximaAsync(FalhasMaximas, CancellationToken.None);

        processamento.Should().Succeed().Which.Should().BeTrue();
        ParcelaDespesa cobrada = (await _api.ObterParceladasAsync()).Single().Parcelas.Single(p => p.TemCobranca);
        cobrada.NumeroParcela.Should().Be(fatura.Parcela.Numero);
        cobrada.Cobranca.Should().Be(new Cobranca(transacao.Id, transacao.ValorAbsoluto));
    }

    [Theory, ApiAutoData]
    public async Task ProcessarProxima_Quando_FaturaImportada_Deve_MarcarAMensagemProcessada(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        await ImportarFaturaAsync(cadastro, fatura);

        await using AsyncServiceScope escopo = _api.ServicosWorker.CreateAsyncScope();
        Result<bool> processamento = await escopo.ServiceProvider
            .GetRequiredService<ProcessadorOutbox>()
            .ProcessarProximaAsync(FalhasMaximas, CancellationToken.None);

        processamento.Should().Succeed().Which.Should().BeTrue();
        (await ObterMensagensFaturaAsync()).Should().ContainSingle(m => m.FoiProcessada).Which.Falhas.Should().Be(0);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarProxima_Quando_DoisEventosMesmoUsuario_Deve_CobrarApenasUmaVez(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        await ImportarFaturaAsync(cadastro, fatura);

        await using AsyncServiceScope primeiroEscopo = _api.ServicosWorker.CreateAsyncScope();
        Result<bool> primeiro = await primeiroEscopo.ServiceProvider
            .GetRequiredService<ProcessadorOutbox>()
            .ProcessarProximaAsync(FalhasMaximas, CancellationToken.None);
        await using AsyncServiceScope segundoEscopo = _api.ServicosWorker.CreateAsyncScope();
        Result<bool> segundo = await segundoEscopo.ServiceProvider
            .GetRequiredService<ProcessadorOutbox>()
            .ProcessarProximaAsync(FalhasMaximas, CancellationToken.None);

        primeiro.Should().Succeed().Which.Should().BeTrue();
        segundo.Should().Succeed().Which.Should().BeTrue();
        (await _api.ObterParceladasAsync()).Single().TransacoesCobranca.Should().ContainSingle();
        (await ObterMensagensFaturaAsync()).Should().HaveCount(QuantidadeMensagensFatura).And.OnlyContain(m => m.FoiProcessada);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarProxima_Quando_FaturaReimportada_Deve_NaoMudarAsCobrancas(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await ImportarFaturaAsync(cadastro, fatura);
        await _api.ProcessarPendentesAsync();
        Pagamento[] pagamentos = await ObterPagamentosAsync();
        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura.Completa());

        await using AsyncServiceScope escopo = _api.ServicosWorker.CreateAsyncScope();
        Result<bool> processamento = await escopo.ServiceProvider
            .GetRequiredService<ProcessadorOutbox>()
            .ProcessarProximaAsync(FalhasMaximas, CancellationToken.None);

        processamento.Should().Succeed().Which.Should().BeTrue();
        (await ObterPagamentosAsync()).Should().Equal(pagamentos);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarProxima_Quando_CanceladoNoTratamento_Deve_DeixarPendenteSemSomarFalha(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        await ImportarFaturaAsync(cadastro, fatura);
        await using NpgsqlConnection bloqueio = await BloquearParcelasAsync();
        // O worker é desligado enquanto o tratador espera a parcela: o cancelamento chega no meio do tratamento.
        using CancellationTokenSource desligamento = new(_esperaAntesDesligar);

        await using AsyncServiceScope escopo = _api.ServicosWorker.CreateAsyncScope();
        Func<Task> processamento = () => escopo.ServiceProvider
            .GetRequiredService<ProcessadorOutbox>()
            .ProcessarProximaAsync(FalhasMaximas, desligamento.Token);

        await processamento.Should().ThrowAsync<OperationCanceledException>();
        await bloqueio.CloseAsync();
        (await ObterMensagensFaturaAsync())
            .Should().OnlyContain(m => !m.FoiProcessada && m.Falhas == 0 && m.UltimoErro == null);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarProxima_Quando_ParcelaBloqueada_Deve_DeixarPendenteComAFalhaEOErro(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        await ImportarFaturaAsync(cadastro, fatura);
        string erro = typeof(DbUpdateException).FullName!;
        await using NpgsqlConnection bloqueio = await BloquearParcelasAsync();

        await using AsyncServiceScope escopo = CriarEscopoTimeoutCurto();
        Result<bool> processamento = await escopo.ServiceProvider
            .GetRequiredService<ProcessadorOutbox>()
            .ProcessarProximaAsync(FalhasMaximas, CancellationToken.None);

        processamento.Should().FailWith(erro);
        await bloqueio.CloseAsync();
        List<MensagemOutbox> mensagens = await ObterMensagensFaturaAsync();
        mensagens.Should().OnlyContain(m => !m.FoiProcessada);
        MensagemOutbox falha = mensagens.Single(m => m.Falhas > 0);
        falha.Falhas.Should().Be(1);
        falha.UltimoErro.Should().Be(erro);
        (await _api.ObterParceladasAsync()).Single().TransacoesCobranca.Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task ProcessarProxima_Quando_FalhasEsgotadas_Deve_IgnorarAMensagem(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        const int falhasMaximas = 1;
        await ImportarFaturaAsync(cadastro, fatura);
        await using NpgsqlConnection bloqueio = await BloquearParcelasAsync();
        await EsgotarFalhasAsync(falhasMaximas);

        await using AsyncServiceScope escopo = CriarEscopoTimeoutCurto();
        Result<bool> processamento = await escopo.ServiceProvider
            .GetRequiredService<ProcessadorOutbox>()
            .ProcessarProximaAsync(falhasMaximas, CancellationToken.None);

        processamento.Should().Succeed().Which.Should().BeFalse();
        await bloqueio.CloseAsync();
        (await ObterMensagensFaturaAsync())
            .Should().HaveCount(QuantidadeMensagensFatura)
            .And.OnlyContain(m => !m.FoiProcessada && m.Falhas == falhasMaximas);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarProxima_Quando_DoisUsuarios_Deve_CobrarCadaUmComoUsuarioEvento(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        FaturaDeTeste fatura)
    {
        Guid[] idsUsuarios = await ImportarFaturasAsync(fatura, cadastro, outroCadastro);
        int quantidadeMensagens = (await ObterMensagensFaturaAsync()).Count;

        List<Result<bool>> processamentos = [];
        for (int i = 0; i < quantidadeMensagens; i++)
        {
            await using AsyncServiceScope escopo = _api.ServicosWorker.CreateAsyncScope();
            processamentos.Add(await escopo.ServiceProvider
                .GetRequiredService<ProcessadorOutbox>()
                .ProcessarProximaAsync(FalhasMaximas, CancellationToken.None));
        }

        processamentos.Should().AllSatisfy(p => p.Should().Succeed().Which.Should().BeTrue());
        List<DespesaParcelada> parceladas = await _api.ObterParceladasAsync();
        parceladas.Single(d => d.IdUsuario == IdUsuario.From(idsUsuarios[0])).TransacoesCobranca.Should().ContainSingle();
        parceladas.Single(d => d.IdUsuario == IdUsuario.From(idsUsuarios[1])).TransacoesCobranca.Should().ContainSingle();
    }

    [Fact]
    public async Task ProcessarProxima_Quando_SemPendente_Deve_RetornarFalso()
    {
        await using AsyncServiceScope escopo = _api.ServicosWorker.CreateAsyncScope();
        Result<bool> processamento = await escopo.ServiceProvider
            .GetRequiredService<ProcessadorOutbox>()
            .ProcessarProximaAsync(FalhasMaximas, CancellationToken.None);

        processamento.Should().Succeed().Which.Should().BeFalse();
    }

    [Theory, ApiAutoData]
    public async Task ProcessarProxima_Quando_FaturaImportada_Deve_AbrirSpanApenasComIdETipoMensagem(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        await ImportarFaturaAsync(cadastro, fatura);
        ConcurrentQueue<Activity> spans = [];
        using ActivityListener ouvinte = OuvinteAtividades.Ouvir(OutboxTelemetria.NomeFonte, spans);

        await using AsyncServiceScope escopo = _api.ServicosWorker.CreateAsyncScope();
        await escopo.ServiceProvider
            .GetRequiredService<ProcessadorOutbox>()
            .ProcessarProximaAsync(FalhasMaximas, CancellationToken.None);

        MensagemOutbox processada = (await ObterMensagensFaturaAsync()).Single(m => m.FoiProcessada);
        Activity span = spans.Should().ContainSingle().Subject;
        span.OperationName.Should().Be("ProcessarMensagem");
        span.Status.Should().Be(ActivityStatusCode.Unset);
        span.Tags.Should().BeEquivalentTo(new Dictionary<string, string?>
        {
            ["IdMensagem"] = processada.Id.ToString(),
            ["TipoEvento"] = "fatura-cartao-importada",
        });
    }

    [Theory, ApiAutoData]
    public async Task ProcessarProxima_Quando_ParcelaBloqueada_Deve_MarcarOSpanComOErro(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        await ImportarFaturaAsync(cadastro, fatura);
        await using NpgsqlConnection bloqueio = await BloquearParcelasAsync();
        ConcurrentQueue<Activity> spans = [];
        using ActivityListener ouvinte = OuvinteAtividades.Ouvir(OutboxTelemetria.NomeFonte, spans);

        await using AsyncServiceScope escopo = CriarEscopoTimeoutCurto();
        await escopo.ServiceProvider
            .GetRequiredService<ProcessadorOutbox>()
            .ProcessarProximaAsync(FalhasMaximas, CancellationToken.None);

        await bloqueio.CloseAsync();
        Activity span = spans.Should().ContainSingle().Subject;
        span.Status.Should().Be(ActivityStatusCode.Error);
        span.StatusDescription.Should().Be(typeof(DbUpdateException).FullName);
        span.Tags.Select(tag => tag.Key).Should().BeEquivalentTo(["IdMensagem", "TipoEvento"]);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarProxima_Quando_TracesNoSeq_Deve_MandarOSpanDaMensagem(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        await ImportarFaturaAsync(cadastro, fatura);
        using SeqFalso seq = new();
        using IHost worker = MontarWorkerComTracesNoSeq(seq);
        // Na partida do host, o OpenTelemetry cria o TracerProvider; sem partida, ele nasce aqui, antes do span.
        TracerProvider tracerProvider = worker.Services.GetRequiredService<TracerProvider>();

        await using (AsyncServiceScope escopo = worker.Services.CreateAsyncScope())
        {
            await escopo.ServiceProvider
                .GetRequiredService<ProcessadorOutbox>()
                .ProcessarProximaAsync(FalhasMaximas, CancellationToken.None);
        }

        tracerProvider.ForceFlush();
        seq.RecebeuAtributo("service.name", "worker").Should().BeTrue();
        seq.Texto.Should().Contain("ProcessarMensagem");
    }

    [Fact]
    public async Task ProcessarProxima_Quando_SemPendente_Deve_NaoAbrirSpan()
    {
        ConcurrentQueue<Activity> spans = [];
        using ActivityListener ouvinte = OuvinteAtividades.Ouvir(OutboxTelemetria.NomeFonte, spans);

        await using AsyncServiceScope escopo = _api.ServicosWorker.CreateAsyncScope();
        await escopo.ServiceProvider
            .GetRequiredService<ProcessadorOutbox>()
            .ProcessarProximaAsync(FalhasMaximas, CancellationToken.None);

        spans.Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task ProcessamentoOutboxWorker_Quando_Iniciado_Deve_MarcarAsPendentesProcessadas(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        await ImportarFaturaAsync(cadastro, fatura);
        IHostedService worker = _api.ServicosWorker.GetServices<IHostedService>().Single();

        await worker.StartAsync(CancellationToken.None);
        List<MensagemOutbox> mensagens = await EsperarProcessadasAsync();
        await worker.StopAsync(CancellationToken.None);

        mensagens.Should().OnlyContain(m => m.FoiProcessada);
        mensagens.Count(m => m.Tipo == TipoMensagemFatura).Should().Be(QuantidadeMensagensFatura);
    }

    [Theory, ApiAutoData]
    public async Task ProcessamentoOutboxWorker_Quando_Iniciado_Deve_CobrarAParcela(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        await ImportarFaturaAsync(cadastro, fatura);
        IHostedService worker = _api.ServicosWorker.GetServices<IHostedService>().Single();

        await worker.StartAsync(CancellationToken.None);
        await EsperarProcessadasAsync();
        await worker.StopAsync(CancellationToken.None);

        (await _api.ObterParceladasAsync()).Single().TransacoesCobranca.Should().ContainSingle();
    }

    private async Task<Guid> ImportarFaturaAsync(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura) =>
        (await ImportarFaturasAsync(fatura, cadastro)).Single();

    /// <summary>
    /// A fatura importada por cada usuário, com os aliases cadastrados e as mensagens deles processadas antes: as
    /// pendentes são só as da fatura.
    /// </summary>
    private async Task<Guid[]> ImportarFaturasAsync(FaturaDeTeste cenario, params CadastrarUsuarioRequest[] cadastros)
    {
        Fatura fatura = cenario.Completa();
        List<Guid> idsUsuarios = [];
        foreach (CadastrarUsuarioRequest cadastro in cadastros)
        {
            Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
            await _api.ResolverPendenciasFaturaAsync(idUsuario, fatura);
            idsUsuarios.Add(idUsuario);
        }

        await _api.ProcessarPendentesAsync();

        foreach (Guid idUsuario in idsUsuarios)
            await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura);

        return idsUsuarios.ToArray();
    }

    private Task<List<MensagemOutbox>> ObterMensagensFaturaAsync() =>
        _api.ObterTodosAsync(db => db.MensagensOutbox.Where(m => m.Tipo == TipoMensagemFatura));

    /// <summary>
    /// O worker montado como o <c>Program.cs</c> dele, com o OpenTelemetry do ServiceDefaults mandando os traces ao
    /// <paramref name="seq"/> e o <c>OTEL_SERVICE_NAME</c> que o AppHost injetaria. O host não é iniciado: o laço não
    /// disputa as mensagens com o teste.
    /// </summary>
    private IHost MontarWorkerComTracesNoSeq(SeqFalso seq)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Testes",
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:controlefinanceiro"] = _api.ConexaoDoContainer,
            ["OpenTelemetry:Traces:Seq:Endpoint"] = seq.UrlTraces,
            ["OTEL_SERVICE_NAME"] = "worker",
        });

        builder.ConfigureOpenTelemetry();
        builder.Services
            .AddApplication()
            .AddInfrastructurePersistence(builder.Configuration)
            .AddWorker();

        return builder.Build();
    }

    /// <summary>
    /// Segura as parcelas numa transação de outra conexão, como uma requisição concorrente que alterasse a mesma despesa:
    /// a cobrança que o tratador grava espera o bloqueio. Nada é gravado; fechar a conexão desfaz a transação e solta o
    /// bloqueio.
    /// </summary>
    private async Task<NpgsqlConnection> BloquearParcelasAsync()
    {
        NpgsqlConnection conexao = new(_api.ConexaoDoContainer);
        await conexao.OpenAsync();
        NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await using NpgsqlCommand comando = new("SELECT 1 FROM parcelas_despesa FOR UPDATE", conexao, transacao);
        await comando.ExecuteNonQueryAsync();

        return conexao;
    }

    /// <summary>
    /// Um escopo do worker com o timeout de comando em 1 segundo: o comando que espera um bloqueio falha logo, como
    /// falharia em produção depois do timeout padrão.
    /// </summary>
    private AsyncServiceScope CriarEscopoTimeoutCurto()
    {
        AsyncServiceScope escopo = _api.ServicosWorker.CreateAsyncScope();
        escopo.ServiceProvider.GetRequiredService<ControleFinanceiroDbContext>().Database.SetCommandTimeout(_timeoutComandoCurto);

        return escopo;
    }

    /// <summary>Processa, falhando, até cada mensagem chegar ao máximo de falhas.</summary>
    private async Task EsgotarFalhasAsync(int falhasMaximas)
    {
        Result<bool> processamento;
        do
        {
            await using AsyncServiceScope escopo = CriarEscopoTimeoutCurto();
            processamento = await escopo.ServiceProvider
                .GetRequiredService<ProcessadorOutbox>()
                .ProcessarProximaAsync(falhasMaximas, CancellationToken.None);
        }
        while (processamento.IsFailure);
    }

    private async Task<Pagamento[]> ObterPagamentosAsync()
    {
        return (await _api.ObterParceladasAsync())
            .Single()
            .Parcelas
            .OrderBy(p => p.NumeroParcela)
            .Select(p => p.Pagamento)
            .ToArray();
    }

    /// <summary>As mensagens, assim que todas estiverem processadas, com um prazo para o laço do worker.</summary>
    private async Task<List<MensagemOutbox>> EsperarProcessadasAsync()
    {
        using CancellationTokenSource prazo = new(_prazoWorker);
        List<MensagemOutbox> mensagens = await _api.ObterTodosAsync(db => db.MensagensOutbox);
        while (mensagens.Exists(m => !m.FoiProcessada) && !prazo.IsCancellationRequested)
        {
            await Task.Delay(_intervaloConferencia, CancellationToken.None);
            mensagens = await _api.ObterTodosAsync(db => db.MensagensOutbox);
        }

        return mensagens;
    }
}
