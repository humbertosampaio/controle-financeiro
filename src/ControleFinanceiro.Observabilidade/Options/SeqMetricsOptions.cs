namespace ControleFinanceiro.Observabilidade.Options;

/// <summary>A seção <c>OpenTelemetry:Metrics:Seq</c>: o destino das métricas no Seq. Vazia, as métricas não vão ao Seq.</summary>
public sealed class SeqMetricsOptions
{
    public const string Secao = "OpenTelemetry:Metrics:Seq";

    /// <summary>A URL de ingestão de métricas OTLP do Seq, completa, como <c>http://127.0.0.1:5341/ingest/otlp/v1/metrics</c>.</summary>
    public string? Endpoint { get; set; }
}
