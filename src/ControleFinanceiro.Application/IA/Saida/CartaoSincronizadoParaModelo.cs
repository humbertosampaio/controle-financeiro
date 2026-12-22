using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>
/// Um cartão da conexão, como a sincronização o deixou: o final do principal, e o período lido com as faturas novas ou
/// só o código da recusa. Nenhum lançamento, nem o número inteiro do cartão, nem os ids.
/// </summary>
public sealed record CartaoSincronizadoParaModelo : ISaidaModelo
{
    /// <summary>Os 4 últimos dígitos do cartão principal; omitido quando a fonte não os informa.</summary>
    [JsonPropertyName("final")]
    public string? Final { get; }

    /// <summary>O período em que as faturas fechadas foram lidas.</summary>
    [JsonPropertyName("periodo")]
    public PeriodoParaModelo? Periodo { get; }

    /// <summary>Quantas faturas lidas já tinham sido importadas, e foram puladas.</summary>
    [JsonPropertyName("jaImportadas")]
    public int? JaImportadas { get; }

    /// <summary>As faturas lidas ainda não importadas, em ordem de vencimento.</summary>
    [JsonPropertyName("faturas")]
    public IReadOnlyList<FaturaSincronizadaParaModelo>? Faturas { get; }

    /// <summary>O código da recusa, quando a leitura do cartão falhou e nada foi gravado nele.</summary>
    [JsonPropertyName("recusa")]
    public string? Recusa { get; }

    private CartaoSincronizadoParaModelo(SufixoCartao? final, Periodo periodo, int jaImportadas, IReadOnlyList<FaturaSincronizadaParaModelo> faturas)
    {
        Final = final;
        Periodo = PeriodoParaModelo.De(periodo);
        JaImportadas = jaImportadas;
        Faturas = faturas;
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
            ? new CartaoSincronizadoParaModelo(final, faturas.Periodo, faturas.JaImportadas, faturas.Novas.Select(FaturaSincronizadaParaModelo.De).ToArray())
            : new CartaoSincronizadoParaModelo(final, (DocumentoMascarado)recusa.Codigo);
    }
}
