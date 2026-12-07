using ControleFinanceiro.Tests.Shared;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using System.Diagnostics;

namespace ControleFinanceiro.Observabilidade.Tests;

/// <summary>
/// O log da API e do worker pelo <c>ConfigureLogging</c> do ServiceDefaults, que manda ao dashboard do Aspire pelas
/// variáveis <c>OTEL_*</c> que o AppHost injeta. O <see cref="SeqFalso"/> faz o papel do dashboard.
/// </summary>
[Collection(LogGlobalCollection.Nome)]
public sealed class ServiceDefaultsLoggingTests : IDisposable
{
    private const string NomeServico = "webapi";

    private readonly SeqFalso _dashboard = new();

    public void Dispose() => _dashboard.Dispose();

    [Theory, AutoData]
    public async Task ConfigureLogging_Quando_EndpointOtlpNoAmbiente_Deve_MandarAoDashboardComServicoETrace(string marcador)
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

        builder.ConfigureLogging();

        using (IHost host = builder.Build())
        using (Activity atividade = new Activity("requisicao").Start())
        {
            host.Services
                .GetRequiredService<ILogger<ServiceDefaultsLoggingTests>>()
                .LogInformation("Evento {Marcador}", marcador);
            await Log.CloseAndFlushAsync();

            _dashboard.Texto.Should().Contain(marcador);
            _dashboard.RecebeuAtributo("service.name", NomeServico).Should().BeTrue();
            byte[] traceId = Convert.FromHexString(atividade.TraceId.ToHexString());
            _dashboard.Requisicoes
                .Single()
                .Corpo.Should()
                .ContainInConsecutiveOrder(traceId);
        }
    }
}
