extern alias webapi;

using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace ControleFinanceiro.WebApi.Tests.Infraestrutura;

/// <summary>
/// Os traces e as métricas da API no Seq local: uma API em memória à parte, no ambiente <c>Testes</c> e no Postgres do container da
/// suíte, com os endpoints de traces e de métricas apontando para o <see cref="SeqFalso"/>, como no desenvolvimento, e o
/// <c>OTEL_SERVICE_NAME</c> que o AppHost injetaria.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class TelemetriaSeqTests : IAsyncLifetime
{
    private const string NomeServico = "webapi";
    private const string AmbienteTestes = "Testes";
    private const string RotaBeneficiarios = "/api/usuarios/{idUsuario}/beneficiarios";
    private const string RotaUsuarios = "/api/usuarios";
    private const string MetricaDuracaoRequisicao = "http.server.request.duration";

    /// <summary>O prazo para o span e a métrica da requisição chegarem ao <see cref="SeqFalso"/>.</summary>
    private static readonly TimeSpan _prazoTelemetria = TimeSpan.FromSeconds(5);

    /// <summary>
    /// O intervalo entre um <see cref="TracerProviderExtensions.ForceFlush"/> (ou <see cref="MeterProviderExtensions.ForceFlush"/>)
    /// e o seguinte, enquanto o que o teste espera não chegou.
    /// </summary>
    private static readonly TimeSpan _intervaloConferencia = TimeSpan.FromMilliseconds(50);

    private readonly ApiComPostgresFixture _api;
    private readonly SeqFalso _seq = new();
    private WebApplicationFactory<webapi::Program> _factory = null!;
    private HttpClient _client = null!;

    public TelemetriaSeqTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync()
    {
        _factory = new WebApplicationFactory<webapi::Program>()
            .WithWebHostBuilder(builder => builder
                // Fora de Development, a API não lê o appsettings.Development.json nem os User Secrets: o Seq só recebe
                // os traces pelo endpoint abaixo. As migrations já vieram da ApiComPostgresFixture.
                .UseEnvironment(AmbienteTestes)
                .UseSetting("ConnectionStrings:controlefinanceiro", _api.ConexaoDoContainer)
                .UseSetting("OpenTelemetry:Traces:Seq:Endpoint", _seq.UrlTraces)
                // Como no desenvolvimento, as métricas também vão ao Seq: um sinal não pode desviar o outro.
                .UseSetting("OpenTelemetry:Metrics:Seq:Endpoint", _seq.UrlMetricas)
                .UseSetting("OTEL_SERVICE_NAME", NomeServico));
        _client = _factory.CreateClient();

        return _api.ResetarBancoAsync();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        _seq.Dispose();
    }

    [Theory, ApiAutoData]
    public async Task Requisicao_Deve_MandarOTraceAoSeqComServicoERota(Guid idUsuario)
    {
        using HttpResponseMessage _ = await _client.GetAsync(new Uri($"/api/usuarios/{idUsuario}/beneficiarios", UriKind.Relative));

        await EsperarSpanRequisicaoAsync(RotaBeneficiarios);
        _seq.Requisicoes
            .Where(requisicao => requisicao.Texto.Contains($"GET {RotaBeneficiarios}", StringComparison.Ordinal))
            .Should().NotBeEmpty()
            .And.OnlyContain(requisicao => requisicao.Caminho == SeqFalso.RotaTraces);
        _seq.RecebeuAtributo("service.name", NomeServico).Should().BeTrue();
        _seq.RecebeuAtributo("http.route", RotaBeneficiarios).Should().BeTrue();
    }

    [Theory, ApiAutoData]
    public async Task Requisicao_Deve_MandarAMetricaDaRequisicaoAoSeq(Guid idUsuario)
    {
        using HttpResponseMessage _ = await _client.GetAsync(new Uri($"/api/usuarios/{idUsuario}/beneficiarios", UriKind.Relative));

        await EsperarMetricaRequisicaoAsync();
        _seq.Requisicoes
            .Where(requisicao => requisicao.Texto.Contains(MetricaDuracaoRequisicao, StringComparison.Ordinal))
            .Should().NotBeEmpty()
            .And.OnlyContain(requisicao => requisicao.Caminho == SeqFalso.RotaMetricas);
    }

    [Theory, ApiAutoData]
    public async Task Requisicao_Quando_QueryString_Deve_MandarOTraceSemOValor(Guid idUsuario, string marcador)
    {
        using HttpResponseMessage _ = await _client.GetAsync(new Uri($"/api/usuarios/{idUsuario}/beneficiarios?filtro={marcador}", UriKind.Relative));

        await EsperarSpanRequisicaoAsync(RotaBeneficiarios);
        _seq.RecebeuAtributo("url.query", "?filtro=Redacted").Should().BeTrue();
        _seq.Texto.Should().NotContain(marcador);
    }

    [Theory, ApiAutoData]
    public async Task Requisicao_Quando_GravaNoBanco_Deve_AbrirOSpanDoBancoComoFilhoDaRequisicao(CadastrarUsuarioRequest cadastro)
    {
        ConcurrentQueue<Activity> spansBanco = [];
        using ActivityListener ouvinte = OuvinteAtividades.Ouvir("Npgsql", spansBanco);

        using HttpResponseMessage _ = await _client.PostAsJsonAsync(new Uri("/api/usuarios", UriKind.Relative), cadastro);

        spansBanco.Should().Contain(span => span.Parent != null && span.Parent.Source.Name == "Microsoft.AspNetCore");
    }

    [Theory, ApiAutoData]
    public async Task Requisicao_Quando_GravaNoBanco_Deve_MandarOSqlSemOsValores(CadastrarUsuarioRequest cadastro)
    {
        using HttpResponseMessage _ = await _client.PostAsJsonAsync(new Uri(RotaUsuarios, UriKind.Relative), cadastro);

        await EsperarSpanRequisicaoAsync(RotaUsuarios);
        _seq.Texto.Should().Contain("INSERT INTO").And.NotContain(cadastro.Nome);
    }

    /// <summary>
    /// Esvazia os traces até o span da requisição à <paramref name="rota"/> chegar ao <see cref="SeqFalso"/>. No
    /// <see cref="Microsoft.AspNetCore.TestHost.TestServer"/>, o cliente recebe a resposta antes de o span da requisição
    /// fechar, e um <see cref="TracerProviderExtensions.ForceFlush"/> logo depois da resposta pode não levá-lo.
    /// </summary>
    private Task EsperarSpanRequisicaoAsync(string rota)
    {
        TracerProvider traces = _factory.Services.GetRequiredService<TracerProvider>();
        return EsvaziarAteAsync(() => traces.ForceFlush(), () => _seq.RecebeuAtributo("http.route", rota));
    }

    /// <summary>
    /// Esvazia as métricas até a duração da requisição chegar ao <see cref="SeqFalso"/>: como o span, ela só é
    /// registrada depois de a resposta chegar ao cliente.
    /// </summary>
    private Task EsperarMetricaRequisicaoAsync()
    {
        MeterProvider metricas = _factory.Services.GetRequiredService<MeterProvider>();
        return EsvaziarAteAsync(
            () => metricas.ForceFlush(),
            () => _seq.Texto.Contains(MetricaDuracaoRequisicao, StringComparison.Ordinal));
    }

    /// <summary>
    /// Repete o <paramref name="esvaziar"/> até o <paramref name="chegou"/> valer ou o prazo acabar: sem lançar, para as
    /// asserções seguintes dizerem o que faltou.
    /// </summary>
    private static async Task EsvaziarAteAsync(Action esvaziar, Func<bool> chegou)
    {
        using CancellationTokenSource prazo = new(_prazoTelemetria);
        esvaziar();
        while (!chegou() && !prazo.IsCancellationRequested)
        {
            await Task.Delay(_intervaloConferencia, CancellationToken.None);
            esvaziar();
        }
    }
}
