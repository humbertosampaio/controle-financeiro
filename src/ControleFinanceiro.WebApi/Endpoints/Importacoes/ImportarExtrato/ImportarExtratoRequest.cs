namespace ControleFinanceiro.WebApi.Endpoints.Importacoes.ImportarExtrato;

/// <summary>
/// Formulário multipart com os campos <c>arquivo</c> e <c>sufixoConta</c>. O sufixo só vale para a fonte cujo arquivo
/// não traz a conta, como o do Mercado Pago.
/// </summary>
public sealed record class ImportarExtratoRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdUsuario { get; init; }

    /// <summary>Vem da rota: o código da fonte do arquivo, como o da <see cref="Domain.Importacoes.FonteImportacao.C6ContaCsv"/>.</summary>
    public string Fonte { get; init; } = string.Empty;

    public IFormFile? Arquivo { get; init; }

    /// <summary>
    /// Os 4 últimos caracteres do número da conta, com o dígito verificador. Obrigatório só nas fontes de
    /// <see cref="Domain.Importacoes.FonteImportacao.ExtratosContaInformada"/>.
    /// </summary>
    public string? SufixoConta { get; init; }
}
