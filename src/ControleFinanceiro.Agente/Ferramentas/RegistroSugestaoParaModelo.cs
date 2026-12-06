using ControleFinanceiro.Application.IA.Saida;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Agente.Ferramentas;

/// <summary>O que o modelo recebe ao registrar: se foi aceito e, na recusa, o motivo. Nenhum texto livre.</summary>
public sealed record RegistroSugestaoParaModelo : ISaidaModelo
{
    [JsonPropertyName("aceita")]
    public bool Aceita { get; }

    [JsonPropertyName("recusa")]
    public string? Recusa { get; }

    private RegistroSugestaoParaModelo(bool aceita, MotivoRecusaSugestao? recusa)
    {
        Aceita = aceita;
        Recusa = recusa?.Name;
    }

    public static RegistroSugestaoParaModelo Aceito() => new(aceita: true, recusa: null);

    public static RegistroSugestaoParaModelo Recusado(MotivoRecusaSugestao recusa) => new(aceita: false, recusa);
}
