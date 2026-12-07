using System.Text.Json.Nodes;

namespace ControleFinanceiro.Tests.Shared.Respostas;

/// <summary>A resposta do <c>listar_vinculos_conciliados</c> num mês válido.</summary>
public sealed class VinculosConciliadosDoMesLidos
{
    public string Mes { get; }
    public IReadOnlyList<VinculoConciliadoLido> Vinculos { get; }

    public VinculosConciliadosDoMesLidos(JsonObject json)
    {
        Mes = json.Texto("mes");
        Vinculos = json["vinculos"]!
            .AsArray()
            .Select(vinculo => new VinculoConciliadoLido(vinculo!.AsObject()))
            .ToArray();
    }
}
