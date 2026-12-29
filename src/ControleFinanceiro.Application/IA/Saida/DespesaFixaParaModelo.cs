using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>O que o modelo vê de uma despesa recorrente num mês, com a despesa dela nele, gerada ou ligada, quando há uma.</summary>
public sealed record DespesaFixaParaModelo : ISaidaModelo
{
    [JsonPropertyName("id")]
    public Guid Id { get; }

    /// <summary>Vazia quando não sobrou letra nem dígito nela.</summary>
    [JsonPropertyName("descricao")]
    public string Descricao { get; }

    [JsonPropertyName("valor")]
    public decimal Valor { get; }

    [JsonPropertyName("diaOcorrencia")]
    public int DiaOcorrencia { get; }

    /// <summary>Omitida quando a recorrente não tem despesa no mês.</summary>
    [JsonPropertyName("despesaDoMes")]
    public DespesaParaModelo? DespesaDoMes { get; }

    /// <summary>
    /// Verdadeiro quando a recorrente não tem despesa no mês e a fatura dela já foi importada: não há compra ligada a ela, e a
    /// geração do mês não cria outra despesa. A compra sem dúvida é ligada sozinha, depois da importação. Omitido nos demais casos.
    /// </summary>
    [JsonPropertyName("faturaFoiImportada")]
    public bool? FaturaFoiImportada { get; }

    private DespesaFixaParaModelo(
        IdDespesaRecorrente id,
        DocumentoMascarado descricao,
        Reais valor,
        DiaOcorrenciaRecorrente diaOcorrencia,
        DespesaParaModelo? despesaDoMes,
        bool? faturaFoiImportada)
    {
        Id = id.Value;
        Descricao = descricao.ConteudoOuVazio;
        Valor = valor;
        DiaOcorrencia = diaOcorrencia;
        DespesaDoMes = despesaDoMes;
        FaturaFoiImportada = faturaFoiImportada;
    }

    /// <param name="despesaDoMes">A despesa da recorrente no mês, ou nulo quando ela não tem uma.</param>
    /// <param name="faturaFoiImportada">Se a fatura da recorrente no crédito que vence no mês já foi importada.</param>
    public static DespesaFixaParaModelo De(DespesaRecorrente recorrente, Despesa? despesaDoMes, bool faturaFoiImportada, MesReferencia mes)
    {
        return new DespesaFixaParaModelo(
            recorrente.Id,
            (DocumentoMascarado)recorrente.Descricao,
            recorrente.Valor,
            recorrente.DiaOcorrencia,
            despesaDoMes is null ? null : DespesaParaModelo.De(despesaDoMes, mes),
            faturaFoiImportada && despesaDoMes is null ? true : null);
    }
}
