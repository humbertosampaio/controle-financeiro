using System.Text.Json.Nodes;

namespace ControleFinanceiro.Tests.Shared.Respostas;

/// <summary>A resposta do <c>listar_vinculos_confirmados</c> num mês válido.</summary>
public sealed class VinculosConfirmadosDoMesLidos
{
    public string Mes { get; }
    public IReadOnlyList<VinculoConfirmadoLido> Vinculos { get; }

    public VinculosConfirmadosDoMesLidos(JsonObject json)
    {
        Mes = json.Texto("mes");
        Vinculos = json["vinculos"]!
            .AsArray()
            .Select(vinculo => new VinculoConfirmadoLido(vinculo!.AsObject()))
            .ToArray();
    }
}
