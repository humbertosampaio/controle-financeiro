using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>O balanço de um mês, só com totais, ou só o erro que impediu de calculá-lo.</summary>
public sealed record BalancoMensalParaModelo : IEnvelopeParaModelo
{
    /// <summary>O mês, como <c>03/2026</c>.</summary>
    [JsonPropertyName("mes")]
    public string? Mes { get; }

    /// <summary>O que entrou nas contas no mês, pela data no extrato.</summary>
    [JsonPropertyName("entradas")]
    public ComposicaoEntradasParaModelo? Entradas { get; }

    /// <summary>A receita prevista que ainda não entrou, uma estimativa; zero no mês que já passou.</summary>
    [JsonPropertyName("receitaAReceber")]
    public decimal? ReceitaAReceber { get; }

    [JsonPropertyName("pago")]
    public decimal? TotalPago { get; }

    [JsonPropertyName("pendente")]
    public decimal? TotalPendente { get; }

    /// <summary>A receita, recebida e a receber, menos o pago e o pendente, negativo quando as despesas passam dela.</summary>
    [JsonPropertyName("saldo")]
    public decimal? SaldoPrevisto { get; }

    [JsonPropertyName(ErroParaModelo.Campos.Erro)]
    public ErroParaModelo? Erro { get; }

    private BalancoMensalParaModelo(
        MesReferencia mes,
        ComposicaoEntradasParaModelo entradas,
        Reais receitaAReceber,
        Reais totalPago,
        Reais totalPendente,
        Reais saldoPrevisto)
    {
        Mes = mes.ToString();
        Entradas = entradas;
        ReceitaAReceber = receitaAReceber;
        TotalPago = totalPago;
        TotalPendente = totalPendente;
        SaldoPrevisto = saldoPrevisto;
    }

    private BalancoMensalParaModelo(ErroParaModelo erro)
    {
        Erro = erro;
    }

    public static BalancoMensalParaModelo De(BalancoMensal balanco)
    {
        return new BalancoMensalParaModelo(
            balanco.Mes,
            ComposicaoEntradasParaModelo.De(balanco.Entradas),
            balanco.ReceitaAReceber,
            balanco.TotalPago,
            balanco.TotalPendente,
            balanco.SaldoPrevisto);
    }

    public static BalancoMensalParaModelo Falha(ErroParaModelo erro) => new(erro);
}
