using ControleFinanceiro.Tests.Shared.Observabilidade;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Metrics;

namespace ControleFinanceiro.Observabilidade.Tests;

/// <summary>
/// As métricas da API e do worker pelo <c>ConfigureOpenTelemetry</c> do ServiceDefaults, mandadas ao Seq local. As do
/// runtime existem sem requisição nenhuma: um <c>ForceFlush</c> basta para mandar um lote.
/// </summary>
public sealed class ServiceDefaultsMetricsTests : IDisposable
{
    private const string NomeServico = "worker";

    private readonly SeqFalso _seq = new();

    public void Dispose() => _seq.Dispose();

    [Theory, AutoData]
    public void ConfigureOpenTelemetry_Quando_EndpointMetricasSeq_Deve_MandarAsMetricasAoSeqComAChave(string apiKey)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = Environments.Production,
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["OpenTelemetry:Metrics:Seq:Endpoint"] = _seq.UrlMetricas,
            ["Seq:ApiKey"] = apiKey,
            ["OTEL_SERVICE_NAME"] = NomeServico,
        });

        builder.ConfigureOpenTelemetry();

        using IHost host = builder.Build();
        host.Services.GetRequiredService<MeterProvider>().ForceFlush();

        _seq.Requisicoes.Should().NotBeEmpty().And.OnlyContain(requisicao => requisicao.Caminho == SeqFalso.RotaMetricas && requisicao.ApiKey == apiKey);
        _seq.RecebeuAtributo("service.name", NomeServico).Should().BeTrue();
        _seq.Texto.Should().Contain("dotnet.");
    }
}
