using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>
/// Um cartão da conexão, como a sincronização o deixou: o final do principal, e o período lido com as faturas novas e os
/// avisos das que não fecham ou só o código da recusa. Nenhum lançamento, nem o número inteiro do cartão, nem os ids.
/// </summary>
public sealed record CartaoSincronizadoParaModelo : ISaidaModelo
{
    /// <summary>Os 4 últimos dígitos do cartão principal; omitido quando a fonte não os informa.</summary>
    [JsonPropertyName("final")]
    public string? Final { get; }

    /// <summary>O período em que as faturas fechadas foram lidas.</summary>
    [JsonPropertyName("periodo")]
    public PeriodoParaModelo? Periodo { get; }

    /// <summary>Quantas faturas lidas já tinham sido importadas, e não foram regravadas.</summary>
    [JsonPropertyName("jaImportadas")]
    public int? JaImportadas { get; }

    /// <summary>As faturas lidas ainda não importadas, em ordem de vencimento.</summary>
    [JsonPropertyName("faturas")]
    public IReadOnlyList<FaturaSincronizadaParaModelo>? Faturas { get; }

    /// <summary>
    /// Um por fatura importada, nova ou antiga, que não soma o total que o banco cobrou, em ordem de vencimento; omitido
    /// quando todas fecham. Traz o total da fatura e a diferença: a saída da conta que a pagou tem o valor do total, e é
    /// com ele que o modelo a encontra.
    /// </summary>
    [JsonPropertyName("avisos")]
    public IReadOnlyList<string>? Avisos { get; }

    /// <summary>O código da recusa, quando a leitura do cartão falhou e nada foi gravado nele.</summary>
    [JsonPropertyName("recusa")]
    public string? Recusa { get; }

    /// <param name="avisos">Os avisos do domínio das faturas que não fecham.</param>
    private CartaoSincronizadoParaModelo(
        SufixoCartao? final,
        Periodo periodo,
        int jaImportadas,
        IReadOnlyList<FaturaSincronizadaParaModelo> faturas,
        IReadOnlyList<DocumentoMascarado> avisos)
    {
        Final = final;
        Periodo = PeriodoParaModelo.De(periodo);
        JaImportadas = jaImportadas;
        Faturas = faturas;
        Avisos = avisos.Count == 0 ? null : avisos.Select(aviso => (string)aviso).ToArray();
    }

    /// <param name="recusa">O código da recusa, fixo no código.</param>
    private CartaoSincronizadoParaModelo(SufixoCartao? final, DocumentoMascarado recusa)
    {
        Final = final;
        Recusa = recusa;
    }

    public static CartaoSincronizadoParaModelo De(CartaoSincronizadoDto cartao)
    {
        SufixoCartao? final = cartao.Cartao.SufixoPrincipal;

        return cartao.Leitura.TryGetValue(out FaturasCartaoDto? faturas, out RecusaOrigemDto? recusa)
            ? Lido(final, faturas)
            : new CartaoSincronizadoParaModelo(final, (DocumentoMascarado)recusa.Codigo);
    }

    private static CartaoSincronizadoParaModelo Lido(SufixoCartao? final, FaturasCartaoDto faturas)
    {
        return new CartaoSincronizadoParaModelo(
            final,
            faturas.Periodo,
            faturas.JaImportadas,
            faturas.Novas.Select(FaturaSincronizadaParaModelo.De).ToArray(),
            faturas.DiferencasTotal.Select(diferenca => (DocumentoMascarado)diferenca.Aviso).ToArray());
    }
}
