using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>
/// O que o modelo vê de uma despesa, de qualquer tipo, num mês: o alvo de um vínculo. O valor e o status são os do
/// pagamento que cai no mês, que na parcelada é o da parcela dele.
/// </summary>
public sealed record DespesaParaModelo : ISaidaModelo
{
    /// <summary>As chaves do JSON que o agente lê da resposta do servidor.</summary>
    public static class Campos
    {
        public const string Id = "id";
    }

    [JsonPropertyName(Campos.Id)]
    public Guid Id { get; }

    /// <summary>Vazia quando não sobrou letra nem dígito nela.</summary>
    [JsonPropertyName("descricao")]
    public string Descricao { get; }

    [JsonPropertyName("dataOcorrencia")]
    public DateOnly DataOcorrencia { get; }

    /// <summary>
    /// O valor efetivo quando paga, o cobrado quando a fatura a cobrou, senão o projetado. Na estornada, é o valor cobrado e
    /// devolvido, que não é gasto.
    /// </summary>
    [JsonPropertyName("valor")]
    public decimal Valor { get; }

    /// <summary>O mês do pagamento, como <c>03/2026</c>.</summary>
    [JsonPropertyName("mes")]
    public string Mes { get; }

    [JsonPropertyName("status")]
    public string Status { get; }

    private DespesaParaModelo(
        IdDespesa id,
        DocumentoMascarado descricao,
        DateOnly dataOcorrencia,
        Reais valor,
        MesReferencia mes,
        StatusPagamento status)
    {
        Id = id.Value;
        Descricao = descricao.ConteudoOuVazio;
        DataOcorrencia = dataOcorrencia;
        Valor = valor;
        Mes = mes.ToString();
        Status = status.Name;
    }

    public static DespesaParaModelo De(DespesaMes despesaMes)
    {
        Despesa despesa = despesaMes.Despesa;
        Pagamento pagamento = despesaMes.Pagamento;

        return new DespesaParaModelo(
            despesa.Id,
            (DocumentoMascarado)despesa.Descricao,
            despesa.DataOcorrencia,
            despesaMes.ValorVigente,
            pagamento.MesReferencia,
            pagamento.Status);
    }

    /// <summary>Lê o pagamento que a própria despesa guarda, sem considerar o pagamento da fatura.</summary>
    /// <exception cref="ArgumentException">Quando a despesa não tem pagamento no mês.</exception>
    public static DespesaParaModelo De(Despesa despesa, MesReferencia mes)
    {
        Pagamento pagamento = despesa
            .PagamentoDoMes(mes)
            .GetValueOrThrow(new ArgumentException("A despesa não tem pagamento no mês.", nameof(despesa)));

        return De(despesa, pagamento);
    }

    /// <param name="pagamento">Um pagamento da despesa.</param>
    /// <remarks>
    /// O valor é o vigente do mês do pagamento: a despesa do cartão cobrada e ainda não paga sai como pendente, com o
    /// valor cobrado.
    /// </remarks>
    internal static DespesaParaModelo De(Despesa despesa, Pagamento pagamento)
    {
        return new DespesaParaModelo(
            despesa.Id,
            (DocumentoMascarado)despesa.Descricao,
            despesa.DataOcorrencia,
            despesa.ValorVigenteDoMes(pagamento.MesReferencia).Value,
            pagamento.MesReferencia,
            pagamento.Status);
    }
}
