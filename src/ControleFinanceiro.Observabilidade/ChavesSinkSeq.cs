namespace ControleFinanceiro.Observabilidade;

/// <summary>As chaves do sink <see cref="SeqOtlpExtensions.SeqOtlp"/> na seção <c>Serilog:WriteTo:Seq</c>.</summary>
public static class ChavesSinkSeq
{
    public const string SecaoSink = "Serilog:WriteTo:Seq";

    /// <summary>A chave de ingestão que o sink recebe, copiada de <see cref="Options.SeqOptions.ApiKey"/>.</summary>
    public const string ApiKey = $"{SecaoSink}:Args:apiKey";
}
