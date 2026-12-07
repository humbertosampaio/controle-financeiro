namespace ControleFinanceiro.Observabilidade.Options;

/// <summary>A seção <c>OpenTelemetry:Traces:Seq</c>: o destino dos traces no Seq. Vazia, os traces não vão ao Seq.</summary>
public sealed class SeqTracesOptions
{
    public const string Secao = "OpenTelemetry:Traces:Seq";

    /// <summary>A URL de ingestão de traces OTLP do Seq, completa, como <c>http://127.0.0.1:5341/ingest/otlp/v1/traces</c>.</summary>
    public string? Endpoint { get; set; }
}
