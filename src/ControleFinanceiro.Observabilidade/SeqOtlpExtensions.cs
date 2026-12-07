using ControleFinanceiro.Observabilidade.Options;
using Serilog;
using Serilog.Configuration;
using Serilog.Core;
using Serilog.Events;
using Serilog.Sinks.OpenTelemetry;

namespace ControleFinanceiro.Observabilidade;

public static class SeqOtlpExtensions
{
    /// <summary>O Seq não recebe nada abaixo disto: o <c>Debug</c> do SDK do MCP traz o JSON-RPC com as transações.</summary>
    public const LogEventLevel NivelMinimo = LogEventLevel.Information;

    private const string AtributoNomeServico = "service.name";

    extension(LoggerSinkConfiguration loggerSinkConfiguration)
    {
        /// <summary>
        /// Manda o log ao Seq por OTLP (HTTP/protobuf). Um <paramref name="restrictedToMinimumLevel"/> abaixo de
        /// <see cref="NivelMinimo"/> é ignorado, e um <paramref name="endpoint"/> vazio não registra o sink OTLP. As
        /// variáveis <c>OTEL_*</c> do ambiente não valem aqui: no AppHost elas apontam para o dashboard do Aspire.
        /// </summary>
        /// <param name="serviceName">O <c>service.name</c> do recurso OTLP, que diz ao Seq de qual processo veio o evento.</param>
        /// <param name="endpoint">
        /// A URL de ingestão de logs OTLP do Seq, como <c>http://127.0.0.1:5341/ingest/otlp/v1/logs</c>. Opcional para a
        /// configuração achar o método mesmo sem ela, quando o <c>appsettings.Development.json</c> não a traz.
        /// </param>
        /// <param name="apiKey">A chave de ingestão, copiada de <see cref="SeqOptions.ApiKey"/> pelo <c>AddLogging</c>.</param>
        /// <param name="restrictedToMinimumLevel">O nível mínimo, nunca abaixo de <see cref="NivelMinimo"/>.</param>
        public LoggerConfiguration SeqOtlp(
            string serviceName,
            string? endpoint = null,
            string? apiKey = null,
            LogEventLevel restrictedToMinimumLevel = NivelMinimo)
        {
            LogEventLevel nivel = restrictedToMinimumLevel < NivelMinimo ? NivelMinimo : restrictedToMinimumLevel;
            ILogEventSink sink = LoggerSinkConfiguration.CreateSink(configuracao => ConfigurarOtlp(configuracao, endpoint, serviceName, apiKey));

            return loggerSinkConfiguration.Sink(sink, nivel);
        }

        private static void ConfigurarOtlp(LoggerSinkConfiguration configuracao, string? endpoint, string serviceName, string? apiKey)
        {
            if (string.IsNullOrWhiteSpace(endpoint))
                return;

            configuracao.OpenTelemetry(
                opcoes =>
                {
                    opcoes.LogsEndpoint = endpoint;
                    opcoes.TracesEndpoint = null;
                    opcoes.Protocol = OtlpProtocol.HttpProtobuf;
                    opcoes.ResourceAttributes = new Dictionary<string, object> { [AtributoNomeServico] = serviceName };

                    if (!string.IsNullOrWhiteSpace(apiKey))
                        opcoes.Headers = new Dictionary<string, string> { [SeqOptions.CabecalhoApiKey] = apiKey };
                },
                ignoreEnvironment: true);
        }
    }
}
