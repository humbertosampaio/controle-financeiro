using System.Text.Json.Nodes;

namespace ControleFinanceiro.Tests.Shared.Respostas;

/// <summary>Um par do gabarito da avaliação, como o agente o lê.</summary>
public sealed class VinculoConciliadoLido
{
    public Guid IdTransacao { get; }
    public Guid IdDespesa { get; }
    public bool DespesaNoMes { get; }
    public bool TransacaoNoMes { get; }
    public bool ApenasDocumento { get; }

    public VinculoConciliadoLido(JsonObject json)
    {
        IdTransacao = json["idTransacao"]!.GetValue<Guid>();
        IdDespesa = json["idDespesa"]!.GetValue<Guid>();
        DespesaNoMes = json["despesaNoMes"]!.GetValue<bool>();
        TransacaoNoMes = json["transacaoNoMes"]!.GetValue<bool>();
        ApenasDocumento = json["apenasDocumento"]!.GetValue<bool>();
    }
}
