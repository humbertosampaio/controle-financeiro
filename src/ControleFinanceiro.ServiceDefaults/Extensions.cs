using ControleFinanceiro.Observabilidade;
using ControleFinanceiro.Observabilidade.Options;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Serilog;

namespace Microsoft.Extensions.Hosting;

// Adds common Aspire services: service discovery, resilience, health checks, and OpenTelemetry.
// This project should be referenced by each service project in your solution.
// To learn more about using this project, see https://aka.ms/dotnet/aspire/service-defaults
public static class Extensions
{
    private const string HealthEndpointPath = "/health";
    private const string AlivenessEndpointPath = "/alive";
    private const string VariavelEndpointOtlp = "OTEL_EXPORTER_OTLP_ENDPOINT";
    private const string NomeExportadorSeq = "seq";

    extension<TBuilder>(TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        public TBuilder AddServiceDefaults()
        {
            builder.ConfigureLogging();

            builder.ConfigureOpenTelemetry();

            builder.AddDefaultHealthChecks();

            builder.Services.AddServiceDiscovery();

            builder.Services.ConfigureHttpClientDefaults(http =>
            {
                // Turn on resilience by default
                http.AddStandardResilienceHandler();

                // Turn on service discovery by default
                http.AddServiceDiscovery();
            });

            // Uncomment the following to restrict the allowed schemes for service discovery.
            // builder.Services.Configure<ServiceDiscoveryOptions>(options =>
            // {
            //     options.AllowedSchemes = ["https"];
            // });

            return builder;
        }

        /// <summary>
        /// O log vai pelo Serilog, com os sinks e os níveis da seção <c>Serilog</c> da configuração. Com o AppHost no ar,
        /// vai também ao dashboard do Aspire, pelas variáveis <c>OTEL_*</c> que ele injeta (endereço, protocolo, chave e
        /// recurso); o <c>TraceId</c> e o <c>SpanId</c> vêm do <see cref="System.Diagnostics.Activity.Current"/>. Traces e
        /// métricas ficam no OpenTelemetry.
        /// </summary>
        public TBuilder ConfigureLogging()
        {
            builder.AddLogging(configuracao =>
            {
                if (string.IsNullOrWhiteSpace(builder.Configuration[VariavelEndpointOtlp]))
                    return;

                configuracao.WriteTo.OpenTelemetry(
                    opcoes => opcoes.OnBeginSuppressInstrumentation = SuppressInstrumentationScope.Begin,
                    variavel => builder.Configuration[variavel]);
            });

            return builder;
        }

        public TBuilder ConfigureOpenTelemetry()
        {
            builder.Services.AddOpenTelemetry()
                .WithMetrics(metrics =>
                {
                    metrics.AddAspNetCoreInstrumentation()
                        .AddHttpClientInstrumentation()
                        .AddRuntimeInstrumentation();
                })
                .WithTracing(tracing =>
                {
                    tracing.AddSource(builder.Environment.ApplicationName)
                        .AddAspNetCoreInstrumentation(tracing =>
                            // Exclude health check requests from tracing
                            tracing.Filter = context =>
                                !context.Request.Path.StartsWithSegments(HealthEndpointPath)
                                && !context.Request.Path.StartsWithSegments(AlivenessEndpointPath)
                        )
                        // Uncomment the following line to enable gRPC instrumentation (requires the OpenTelemetry.Instrumentation.GrpcNetClient package)
                        //.AddGrpcClientInstrumentation()
                        .AddHttpClientInstrumentation();
                });

            builder.AddOpenTelemetryExporters();

            return builder;
        }

        private TBuilder AddOpenTelemetryExporters()
        {
            // Um exportador por sinal, e não o UseOtlpExporter, que não aceita outro AddOtlpExporter no mesmo container.
            // Os dois leem as variáveis OTEL_* que o AppHost injeta. O log vai ao dashboard pelo Serilog.
            if (!string.IsNullOrWhiteSpace(builder.Configuration[VariavelEndpointOtlp]))
            {
                builder.Services.AddOpenTelemetry()
                    .WithMetrics(metrics => metrics.AddOtlpExporter())
                    .WithTracing(tracing => tracing.AddOtlpExporter());
            }

            builder.AddSeqTracesExporter();

            // Uncomment the following lines to enable the Azure Monitor exporter (requires the Azure.Monitor.OpenTelemetry.AspNetCore package)
            //if (!string.IsNullOrEmpty(builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
            //{
            //    builder.Services.AddOpenTelemetry()
            //       .UseAzureMonitor();
            //}

            return builder;
        }

        /// <summary>
        /// Manda os traces também ao Seq local, por um exportador próprio, com o endpoint de
        /// <see cref="SeqTracesOptions.Endpoint"/> e a chave de <see cref="SeqOptions.ApiKey"/>. Sem o endpoint,
        /// o exportador não é registrado. O endpoint, o protocolo e os headers das variáveis <c>OTEL_*</c>, que apontam
        /// para o dashboard, não valem para ele; com o Seq fora do ar, o lote é descartado sem bloquear o processo.
        /// </summary>
        private TBuilder AddSeqTracesExporter()
        {
            string? endpoint = builder.Configuration.GetSection(SeqTracesOptions.Secao).Get<SeqTracesOptions>()?.Endpoint;
            if (string.IsNullOrWhiteSpace(endpoint))
                return builder;

            string? apiKey = builder.Configuration.GetSection(SeqOptions.Secao).Get<SeqOptions>()?.ApiKey;
            builder.Services.AddOpenTelemetry()
                .WithTracing(tracing => tracing.AddOtlpExporter(NomeExportadorSeq, opcoes =>
                {
                    opcoes.Endpoint = new Uri(endpoint);
                    opcoes.Protocol = OtlpExportProtocol.HttpProtobuf;
                    opcoes.Headers = string.IsNullOrWhiteSpace(apiKey) ? string.Empty : $"{SeqOptions.CabecalhoApiKey}={apiKey}";
                }));

            return builder;
        }

        public TBuilder AddDefaultHealthChecks()
        {
            builder.Services.AddHealthChecks()
                // Add a default liveness check to ensure app is responsive
                .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);

            return builder;
        }
    }

    extension(WebApplication app)
    {
        public WebApplication MapDefaultEndpoints()
        {
            // Adding health checks endpoints to applications in non-development environments has security implications.
            // See https://aka.ms/dotnet/aspire/healthchecks for details before enabling these endpoints in non-development environments.
            if (app.Environment.IsDevelopment())
            {
                // All health checks must pass for app to be considered ready to accept traffic after starting
                app.MapHealthChecks(HealthEndpointPath);

                // Only health checks tagged with the "live" tag must pass for app to be considered alive
                app.MapHealthChecks(AlivenessEndpointPath, new HealthCheckOptions
                {
                    Predicate = r => r.Tags.Contains("live")
                });
            }

            return app;
        }
    }
}
