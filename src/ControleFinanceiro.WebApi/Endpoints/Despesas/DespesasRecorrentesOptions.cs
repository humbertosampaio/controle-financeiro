namespace ControleFinanceiro.WebApi.Endpoints.Despesas;

/// <summary>A seção <c>DespesasRecorrentes</c> da configuração.</summary>
public sealed record DespesasRecorrentesOptions
{
    public const string Secao = "DespesasRecorrentes";

    /// <summary>
    /// A margem de valor, em porcentagem, da recorrente cadastrada sem uma. É copiada para a recorrente no cadastro:
    /// mudá-la só vale para as próximas.
    /// </summary>
    /// <remarks>Anulável para a ausência não virar zero, que é uma margem válida.</remarks>
    public decimal? MargemValorPadrao { get; init; }
}
