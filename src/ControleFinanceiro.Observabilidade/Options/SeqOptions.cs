namespace ControleFinanceiro.Observabilidade.Options;

/// <summary>
/// A seção <c>Seq</c>: o que é do servidor Seq, e não de um sinal. A chave de ingestão fica só nos User Secrets e vale
/// para o log, para os traces e para as métricas.
/// </summary>
public sealed class SeqOptions
{
    public const string Secao = "Seq";

    /// <summary>O header em que o Seq espera a chave de ingestão.</summary>
    public const string CabecalhoApiKey = "X-Seq-ApiKey";

    public string? ApiKey { get; set; }
}
