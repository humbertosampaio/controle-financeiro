using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>O que entrou nas contas num mês, só com os totais de cada parte: nem quem pagou nem quantas entradas foram.</summary>
public sealed record ComposicaoEntradasParaModelo : ISaidaModelo
{
    [JsonPropertyName("total")]
    public decimal Total { get; }

    [JsonPropertyName("receita")]
    public decimal Receita { get; }

    [JsonPropertyName("rendaEmpresas")]
    public decimal RendaEmpresas { get; }

    [JsonPropertyName("rendimentos")]
    public decimal Rendimentos { get; }

    [JsonPropertyName("terceiros")]
    public decimal Terceiros { get; }

    [JsonPropertyName("contasProprias")]
    public decimal ContasProprias { get; }

    [JsonPropertyName("devolucoesAporte")]
    public decimal DevolucoesAporte { get; }

    [JsonPropertyName("capitalInvestimento")]
    public decimal CapitalInvestimento { get; }

    private ComposicaoEntradasParaModelo(
        Reais total,
        Reais receita,
        Reais rendaEmpresas,
        Reais rendimentos,
        Reais terceiros,
        Reais contasProprias,
        Reais devolucoesAporte,
        Reais capitalInvestimento)
    {
        Total = total;
        Receita = receita;
        RendaEmpresas = rendaEmpresas;
        Rendimentos = rendimentos;
        Terceiros = terceiros;
        ContasProprias = contasProprias;
        DevolucoesAporte = devolucoesAporte;
        CapitalInvestimento = capitalInvestimento;
    }

    public static ComposicaoEntradasParaModelo De(ComposicaoEntradas entradas)
    {
        return new ComposicaoEntradasParaModelo(
            entradas.Total,
            entradas.Receita,
            entradas.RendaEmpresas,
            entradas.Rendimentos,
            entradas.Terceiros,
            entradas.ContasProprias,
            entradas.DevolucoesAporte,
            entradas.CapitalInvestimento);
    }
}
