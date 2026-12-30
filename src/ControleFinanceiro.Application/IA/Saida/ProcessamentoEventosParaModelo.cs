using ControleFinanceiro.Application.Abstractions;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>Quantos eventos o worker ainda não tratou, sem o tipo, o conteúdo nem o erro de nenhum.</summary>
public sealed record ProcessamentoEventosParaModelo : ISaidaModelo
{
    [JsonPropertyName("pendentesSemFalha")]
    public int QuantidadePendentesSemFalha { get; }

    [JsonPropertyName("pendentesComFalha")]
    public int QuantidadePendentesComFalha { get; }

    private ProcessamentoEventosParaModelo(int quantidadePendentesSemFalha, int quantidadePendentesComFalha)
    {
        QuantidadePendentesSemFalha = quantidadePendentesSemFalha;
        QuantidadePendentesComFalha = quantidadePendentesComFalha;
    }

    public static ProcessamentoEventosParaModelo De(EventosPendentesDto contagem) =>
        new(contagem.QuantidadePendentesSemFalha, contagem.QuantidadePendentesComFalha);
}
