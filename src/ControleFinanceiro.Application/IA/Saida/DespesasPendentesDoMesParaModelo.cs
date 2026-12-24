using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>As despesas que aguardam vínculo num mês, ou só o erro que impediu de listá-las.</summary>
public sealed record DespesasPendentesDoMesParaModelo : IEnvelopeParaModelo
{
    /// <summary>As chaves do JSON que o agente lê da resposta do servidor.</summary>
    public static class Campos
    {
        public const string DespesasPendentes = "despesasPendentes";
    }

    /// <summary>O mês, como <c>03/2026</c>.</summary>
    [JsonPropertyName("mes")]
    public string? Mes { get; }

    [JsonPropertyName(Campos.DespesasPendentes)]
    public IReadOnlyList<DespesaPendenteParaModelo>? DespesasPendentes { get; }

    [JsonPropertyName(ErroParaModelo.Campos.Erro)]
    public ErroParaModelo? Erro { get; }

    private DespesasPendentesDoMesParaModelo(MesReferencia mes, IReadOnlyList<DespesaPendenteParaModelo> despesasPendentes)
    {
        Mes = mes.ToString();
        DespesasPendentes = despesasPendentes;
    }

    private DespesasPendentesDoMesParaModelo(ErroParaModelo erro)
    {
        Erro = erro;
    }

    public static DespesasPendentesDoMesParaModelo De(MesReferencia mes, IReadOnlyList<DespesaPendenteParaModelo> despesasPendentes) =>
        new(mes, despesasPendentes);

    public static DespesasPendentesDoMesParaModelo Falha(ErroParaModelo erro) => new(erro);
}
