using ControleFinanceiro.Tests.Shared;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Trace;
using System.Diagnostics;

namespace ControleFinanceiro.Observabilidade.Tests;

/// <summary>
/// Os traces da API e do worker pelo <c>ConfigureOpenTelemetry</c> do ServiceDefaults. O <see cref="SeqFalso"/> faz o
/// papel do dashboard do Aspire, que o AppHost aponta pelas variáveis <c>OTEL_*</c>.
/// </summary>
public sealed class ServiceDefaultsTracesTests : IDisposable
{
    private const string NomeServico = "webapi";
    private const string RotaTracesOtlp = "/v1/traces";

    private readonly SeqFalso _dashboard = new();

    public void Dispose() => _dashboard.Dispose();

    [Theory, AutoData]
    public void ConfigureOpenTelemetry_Quando_EndpointOtlpNoAmbiente_Deve_MandarTracesAoDashboard(string nomeSpan)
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

        builder.ConfigureOpenTelemetry();

        using IHost host = builder.Build();
        TracerProvider tracerProvider = host.Services.GetRequiredService<TracerProvider>();
        using (ActivitySource fonte = new(builder.Environment.ApplicationName))
            fonte.StartActivity(nomeSpan)!.Dispose();
        tracerProvider.ForceFlush();

        RequisicaoSeq requisicao = _dashboard.Requisicoes.Should().ContainSingle().Subject;
        requisicao.Caminho.Should().Be(RotaTracesOtlp);
        requisicao.Texto.Should().Contain(nomeSpan);
        _dashboard.RecebeuAtributo("service.name", NomeServico).Should().BeTrue();
    }
}
