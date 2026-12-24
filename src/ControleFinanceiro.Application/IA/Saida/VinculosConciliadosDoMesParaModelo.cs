using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>O gabarito da avaliação de um mês, ou só o erro que impediu de listá-lo.</summary>
public sealed record VinculosConciliadosDoMesParaModelo : IEnvelopeParaModelo
{
    /// <summary>As chaves do JSON que o agente lê da resposta do servidor.</summary>
    public static class Campos
    {
        public const string Vinculos = "vinculos";
    }

    /// <summary>O mês, como <c>03/2026</c>.</summary>
    [JsonPropertyName("mes")]
    public string? Mes { get; }

    [JsonPropertyName(Campos.Vinculos)]
    public IReadOnlyList<VinculoConciliadoParaModelo>? Vinculos { get; }

    [JsonPropertyName(ErroParaModelo.Campos.Erro)]
    public ErroParaModelo? Erro { get; }

    private VinculosConciliadosDoMesParaModelo(MesReferencia mes, IReadOnlyList<VinculoConciliadoParaModelo> vinculos)
    {
        Mes = mes.ToString();
        Vinculos = vinculos;
    }

    private VinculosConciliadosDoMesParaModelo(ErroParaModelo erro)
    {
        Erro = erro;
    }

    public static VinculosConciliadosDoMesParaModelo De(MesReferencia mes, IReadOnlyList<VinculoConciliadoParaModelo> vinculos) => new(mes, vinculos);

    public static VinculosConciliadosDoMesParaModelo Falha(ErroParaModelo erro) => new(erro);
}
