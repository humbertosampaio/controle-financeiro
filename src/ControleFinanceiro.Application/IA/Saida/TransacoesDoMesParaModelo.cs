using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>As transações de um mês, ou só o erro que impediu de listá-las.</summary>
public sealed record TransacoesDoMesParaModelo : IEnvelopeParaModelo
{
    /// <summary>As chaves do JSON que o agente lê da resposta do servidor.</summary>
    public static class Campos
    {
        public const string Transacoes = "transacoes";
    }

    /// <summary>O mês, como <c>03/2026</c>.</summary>
    [JsonPropertyName("mes")]
    public string? Mes { get; }

    [JsonPropertyName(Campos.Transacoes)]
    public IReadOnlyList<TransacaoParaModelo>? Transacoes { get; }

    [JsonPropertyName(ErroParaModelo.Campos.Erro)]
    public ErroParaModelo? Erro { get; }

    private TransacoesDoMesParaModelo(MesReferencia mes, IReadOnlyList<TransacaoParaModelo> transacoes)
    {
        Mes = mes.ToString();
        Transacoes = transacoes;
    }

    private TransacoesDoMesParaModelo(ErroParaModelo erro)
    {
        Erro = erro;
    }

    public static TransacoesDoMesParaModelo De(MesReferencia mes, IReadOnlyList<TransacaoParaModelo> transacoes) => new(mes, transacoes);

    public static TransacoesDoMesParaModelo Falha(ErroParaModelo erro) => new(erro);
}
