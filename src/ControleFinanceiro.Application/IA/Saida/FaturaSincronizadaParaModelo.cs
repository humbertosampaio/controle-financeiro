using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>
/// Uma fatura fechada nova de um cartão, como a sincronização a deixou: o vencimento, e o final e as contagens de cada
/// cartão da fatura gravada ou só o código da recusa. Nenhum lançamento nem os ids.
/// </summary>
public sealed record FaturaSincronizadaParaModelo : ISaidaModelo
{
    [JsonPropertyName("vencimento")]
    public DateOnly Vencimento { get; }

    /// <summary>Um item por cartão da fatura, na ordem em que os finais aparecem nela.</summary>
    [JsonPropertyName("cartoes")]
    public IReadOnlyList<CartaoImportadoParaModelo>? Cartoes { get; }

    /// <summary>
    /// Os textos de beneficiário distintos da fatura que ainda não são alias: as compras deles ficam sem despesa até o
    /// alias.
    /// </summary>
    [JsonPropertyName("beneficiariosSemAlias")]
    public int? BeneficiariosSemAlias { get; }

    /// <summary>Avisos de texto fixo do domínio, que não impediram a gravação.</summary>
    [JsonPropertyName("avisos")]
    public IReadOnlyList<string>? Avisos { get; }

    /// <summary>O código da recusa, quando nada foi gravado da fatura.</summary>
    [JsonPropertyName("recusa")]
    public string? Recusa { get; }

    /// <param name="avisos">Os avisos do domínio, que só trazem texto fixo.</param>
    private FaturaSincronizadaParaModelo(
        DateOnly vencimento,
        IReadOnlyList<CartaoImportadoParaModelo> cartoes,
        int beneficiariosSemAlias,
        IReadOnlyList<DocumentoMascarado> avisos)
    {
        Vencimento = vencimento;
        Cartoes = cartoes;
        BeneficiariosSemAlias = beneficiariosSemAlias;
        Avisos = avisos.Count == 0 ? null : avisos.Select(aviso => (string)aviso).ToArray();
    }

    /// <param name="recusa">O código da recusa, fixo no código.</param>
    private FaturaSincronizadaParaModelo(DateOnly vencimento, DocumentoMascarado recusa)
    {
        Vencimento = vencimento;
        Recusa = recusa;
    }

    public static FaturaSincronizadaParaModelo De(FaturaSincronizadaDto fatura)
    {
        return fatura.Importacao.TryGetValue(out FaturaImportadaDto? importada, out RecusaOrigemDto? recusa)
            ? Gravada(fatura.Vencimento, importada)
            : new FaturaSincronizadaParaModelo(fatura.Vencimento, (DocumentoMascarado)recusa.Codigo);
    }

    private static FaturaSincronizadaParaModelo Gravada(DateOnly vencimento, FaturaImportadaDto importada)
    {
        DocumentoMascarado[] avisos = new[] { importada.PagamentoFaturaAnterior, importada.VencimentoCicloCartoes }
            .Where(conferencia => conferencia.IsFailure)
            .Select(conferencia => (DocumentoMascarado)conferencia.Error)
            .ToArray();

        return new FaturaSincronizadaParaModelo(
            vencimento,
            importada.Cartoes.Select(CartaoImportadoParaModelo.De).ToArray(),
            importada.BeneficiariosSemAlias,
            avisos);
    }
}
