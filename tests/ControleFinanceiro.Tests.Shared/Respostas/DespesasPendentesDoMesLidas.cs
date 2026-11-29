using System.Text.Json.Nodes;

namespace ControleFinanceiro.Tests.Shared.Respostas;

/// <summary>A resposta do <c>listar_despesas_pendentes</c> num mês válido.</summary>
public sealed class DespesasPendentesDoMesLidas
{
    public string Mes { get; }
    public IReadOnlyList<DespesaPendenteLida> DespesasPendentes { get; }

    public DespesasPendentesDoMesLidas(JsonObject json)
    {
        Mes = json.Texto("mes");
        DespesasPendentes = json["despesasPendentes"]!
            .AsArray()
            .Select(despesaPendente => new DespesaPendenteLida(despesaPendente!.AsObject()))
            .ToArray();
    }
}
