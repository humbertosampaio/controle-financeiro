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

        EsvaziarTraces();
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

        _factory.Services.GetRequiredService<MeterProvider>().ForceFlush();
        _seq.Requisicoes
            .Where(requisicao => requisicao.Texto.Contains("http.server.request.duration", StringComparison.Ordinal))
            .Should().NotBeEmpty()
            .And.OnlyContain(requisicao => requisicao.Caminho == SeqFalso.RotaMetricas);
    }

    [Theory, ApiAutoData]
    public async Task Requisicao_Quando_QueryString_Deve_MandarOTraceSemOValor(Guid idUsuario, string marcador)
    {
        using HttpResponseMessage _ = await _client.GetAsync(new Uri($"/api/usuarios/{idUsuario}/beneficiarios?filtro={marcador}", UriKind.Relative));

        EsvaziarTraces();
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
        using HttpResponseMessage _ = await _client.PostAsJsonAsync(new Uri("/api/usuarios", UriKind.Relative), cadastro);

        EsvaziarTraces();
        _seq.Texto.Should().Contain("INSERT INTO").And.NotContain(cadastro.Nome);
    }

    private void EsvaziarTraces() => _factory.Services.GetRequiredService<TracerProvider>().ForceFlush();
}
