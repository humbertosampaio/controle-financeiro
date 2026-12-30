using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>O que o modelo vê de uma despesa recorrente num mês, com a despesa dela nele, gravada ou só prevista.</summary>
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

    [JsonPropertyName("despesaDoMes")]
    public DespesaParaModelo DespesaDoMes { get; }

    /// <summary>
    /// Verdadeiro quando a despesa do mês está <see cref="SituacaoDespesaMes.AConferir"/>: a compra dela pode já estar na fatura.
    /// Omitido nos demais casos.
    /// </summary>
    [JsonPropertyName("aConferir")]
    public bool? AConferir { get; }

    private DespesaFixaParaModelo(
        IdDespesaRecorrente id,
        DocumentoMascarado descricao,
        Reais valor,
        DiaOcorrenciaRecorrente diaOcorrencia,
        DespesaParaModelo despesaDoMes,
        bool? aConferir)
    {
        Id = id.Value;
        Descricao = descricao.ConteudoOuVazio;
        Valor = valor;
        DiaOcorrencia = diaOcorrencia;
        DespesaDoMes = despesaDoMes;
        AConferir = aConferir;
    }

    /// <param name="despesaMes">A despesa da recorrente no mês.</param>
    /// <exception cref="ArgumentException">Quando a despesa não tem pagamento no mês.</exception>
    public static DespesaFixaParaModelo De(DespesaRecorrente recorrente, DespesaMes despesaMes, MesReferencia mes)
    {
        return new DespesaFixaParaModelo(
            recorrente.Id,
            (DocumentoMascarado)recorrente.Descricao,
            recorrente.Valor,
            recorrente.DiaOcorrencia,
            despesaMes.Despesa.ParaModelo(mes),
            despesaMes.Situacao == SituacaoDespesaMes.AConferir ? true : null);
    }
}
