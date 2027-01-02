using System.Text.Json.Nodes;

namespace ControleFinanceiro.Tests.Shared.Respostas;

/// <summary>
/// A resposta do <c>balanco_mensal</c> num mês válido. Os nomes do JSON divergem das propriedades do tipo de saída
/// (<c>TotalPago</c>, <c>TotalPendente</c>, <c>SaldoPrevisto</c>): ler <c>pago</c>, <c>pendente</c> e <c>saldo</c> prova
/// que os atributos chegaram ao modelo.
/// </summary>
public sealed class BalancoLido
{
    public string Mes { get; }
    public EntradasLidas Entradas { get; }
    public decimal ReceitaAReceber { get; }
    public decimal Pago { get; }
    public decimal Pendente { get; }
    public decimal Saldo { get; }

    public BalancoLido(JsonObject json)
    {
        Mes = json.Texto("mes");
        Entradas = new EntradasLidas(json["entradas"]!.AsObject());
        ReceitaAReceber = json["receitaAReceber"]!.GetValue<decimal>();
        Pago = json["pago"]!.GetValue<decimal>();
        Pendente = json["pendente"]!.GetValue<decimal>();
        Saldo = json["saldo"]!.GetValue<decimal>();
    }
}
