namespace ControleFinanceiro.WebApi.Endpoints.Importacoes.PreVisualizarFatura;

/// <summary>
/// Formulário multipart com os campos <c>arquivo</c> e <c>dataVencimento</c>. O vencimento só vale para a fonte cujo
/// arquivo não o traz, como o do C6.
/// </summary>
public sealed record class PreVisualizarFaturaRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdUsuario { get; init; }

    /// <summary>Vem da rota: o código da fonte do arquivo, como o da <see cref="Domain.Importacoes.FonteImportacao.C6CartaoCsv"/>.</summary>
    public string Fonte { get; init; } = string.Empty;

    public IFormFile? Arquivo { get; init; }

    /// <summary>
    /// A data de vencimento da fatura, em <c>yyyy-MM-dd</c>. Obrigatória nas fontes de
    /// <see cref="Domain.Importacoes.FonteImportacao.FaturasVencimentoInformado"/> e recusada nos outros, que a
    /// trazem no arquivo.
    /// </summary>
    public DateOnly? DataVencimento { get; init; }
}
