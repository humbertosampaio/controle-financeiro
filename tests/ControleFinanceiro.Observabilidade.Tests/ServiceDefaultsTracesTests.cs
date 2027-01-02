using ControleFinanceiro.Tests.Shared.Observabilidade;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Trace;
using System.Diagnostics;

namespace ControleFinanceiro.Observabilidade.Tests;

/// <summary>
/// Os traces da API e do worker pelo <c>ConfigureOpenTelemetry</c> do ServiceDefaults. Um <see cref="SeqFalso"/> faz o
/// papel do dashboard do Aspire, que o AppHost aponta pelas variáveis <c>OTEL_*</c>, e outro o do Seq local.
/// </summary>
public sealed class ServiceDefaultsTracesTests : IDisposable
{
    private const string NomeServico = "webapi";
    private const string RotaTracesOtlp = "/v1/traces";

    private readonly SeqFalso _dashboard = new();
    private readonly SeqFalso _seq = new();

    public void Dispose()
    {
        _dashboard.Dispose();
        _seq.Dispose();
    }

    [Theory, AutoData]
    public void ConfigureOpenTelemetry_Quando_EndpointOtlpNoAmbiente_Deve_MandarTracesAoDashboard(string nomeSpan)
    {
        RegistrarSpan(new Dictionary<string, string?>(), nomeSpan);

        RequisicaoSeq requisicao = _dashboard.Requisicoes.Should().ContainSingle(requisicao => requisicao.Caminho == RotaTracesOtlp).Subject;
        requisicao.Texto.Should().Contain(nomeSpan);
        _dashboard.RecebeuAtributo("service.name", NomeServico).Should().BeTrue();
    }

    [Theory, AutoData]
    public void ConfigureOpenTelemetry_Quando_EndpointSeq_Deve_MandarTracesAoSeqComAChave(string nomeSpan, string apiKey)
    {
        RegistrarSpan(
            new Dictionary<string, string?>
            {
                ["OpenTelemetry:Traces:Seq:Endpoint"] = _seq.UrlTraces,
                ["Seq:ApiKey"] = apiKey,
            },
            nomeSpan);

        RequisicaoSeq requisicao = _seq.Requisicoes.Should().ContainSingle().Subject;
        requisicao.Caminho.Should().Be(SeqFalso.RotaTraces);
        requisicao.ApiKey.Should().Be(apiKey);
        requisicao.Texto.Should().Contain(nomeSpan);
        _seq.RecebeuAtributo("service.name", NomeServico).Should().BeTrue();
    }

    [Theory, AutoData]
    public void ConfigureOpenTelemetry_Quando_EndpointSeq_Deve_ManterODashboardSemAChaveSeq(string nomeSpan, string apiKey)
    {
        RegistrarSpan(
            new Dictionary<string, string?>
            {
                ["OpenTelemetry:Traces:Seq:Endpoint"] = _seq.UrlTraces,
                ["Seq:ApiKey"] = apiKey,
            },
            nomeSpan);

        RequisicaoSeq requisicao = _dashboard.Requisicoes.Should().ContainSingle(requisicao => requisicao.Caminho == RotaTracesOtlp).Subject;
        requisicao.Texto.Should().Contain(nomeSpan);
        requisicao.ApiKey.Should().BeNull();
    }

    [Theory, AutoData]
    public void ConfigureOpenTelemetry_Quando_EndpointsTracesEMetricasSeq_Deve_MandarOsTracesARotaDeTraces(string nomeSpan)
    {
        RegistrarSpan(
            new Dictionary<string, string?>
            {
                ["OpenTelemetry:Traces:Seq:Endpoint"] = _seq.UrlTraces,
                ["OpenTelemetry:Metrics:Seq:Endpoint"] = _seq.UrlMetricas,
            },
            nomeSpan);

        _seq.Requisicoes
            .Where(requisicao => requisicao.Texto.Contains(nomeSpan, StringComparison.Ordinal))
            .Should().ContainSingle()
            .Which.Caminho.Should().Be(SeqFalso.RotaTraces);
    }

    /// <summary>
    /// Sobe o host com o dashboard nas variáveis <c>OTEL_*</c> e a <paramref name="configuracao"/> do caso, abre e fecha um
    /// span na fonte do host e esvazia os exportadores. O host é iniciado, como na partida da aplicação.
    /// </summary>
    private void RegistrarSpan(Dictionary<string, string?> configuracao, string nomeSpan)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = Environments.Production,
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["OTEL_EXPORTER_OTLP_ENDPOINT"] = _dashboard.Url,
            ["OTEL_EXPORTER_OTLP_PROTOCOL"] = "http/protobuf",
            ["OTEL_SERVICE_NAME"] = NomeServico,
        });
        builder.Configuration.AddInMemoryCollection(configuracao);

        builder.ConfigureOpenTelemetry();

        using IHost host = builder.Build();
        // Como na partida da aplicação: o serviço do OpenTelemetry monta as métricas e os traces na ordem dele.
        host.Start();
        TracerProvider tracerProvider = host.Services.GetRequiredService<TracerProvider>();
        using (ActivitySource fonte = new(builder.Environment.ApplicationName))
            fonte.StartActivity(nomeSpan)!.Dispose();
        tracerProvider.ForceFlush();
    }
}
