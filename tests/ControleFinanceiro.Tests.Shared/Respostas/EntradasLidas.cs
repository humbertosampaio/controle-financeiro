using System.Text.Json.Nodes;

namespace ControleFinanceiro.Tests.Shared.Respostas;

/// <summary>As entradas do mês na resposta do <c>balanco_mensal</c>, com o total de cada parte.</summary>
public sealed class EntradasLidas
{
    public decimal Total { get; }
    public decimal Receita { get; }
    public decimal RendaEmpresas { get; }
    public decimal Rendimentos { get; }
    public decimal Terceiros { get; }
    public decimal ContasProprias { get; }
    public decimal DevolucoesAporte { get; }
    public decimal CapitalInvestimento { get; }

    public EntradasLidas(JsonObject json)
    {
        Total = json["total"]!.GetValue<decimal>();
        Receita = json["receita"]!.GetValue<decimal>();
        RendaEmpresas = json["rendaEmpresas"]!.GetValue<decimal>();
        Rendimentos = json["rendimentos"]!.GetValue<decimal>();
        Terceiros = json["terceiros"]!.GetValue<decimal>();
        ContasProprias = json["contasProprias"]!.GetValue<decimal>();
        DevolucoesAporte = json["devolucoesAporte"]!.GetValue<decimal>();
        CapitalInvestimento = json["capitalInvestimento"]!.GetValue<decimal>();
    }
}
