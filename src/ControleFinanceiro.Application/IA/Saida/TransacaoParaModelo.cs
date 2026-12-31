using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>O que o modelo vê de uma transação. O <see cref="Id"/> é gerado por nós, e não vem do banco emissor.</summary>
public sealed record TransacaoParaModelo : ISaidaModelo
{
    /// <summary>As chaves do JSON que o agente lê da resposta do servidor.</summary>
    public static class Campos
    {
        public const string Id = "id";
    }

    [JsonPropertyName(Campos.Id)]
    public Guid Id { get; }

    [JsonPropertyName("data")]
    public DateOnly Data { get; }

    [JsonPropertyName("valor")]
    public decimal Valor { get; }

    /// <summary>Vazia quando não sobrou letra nem dígito nela.</summary>
    [JsonPropertyName("descricao")]
    public string Descricao { get; }

    /// <summary>Omitida quando não há ou quando não sobrou letra nem dígito nela. Nos Pix do C6, é ela que diz quem recebeu.</summary>
    [JsonPropertyName("contraparte")]
    public string? Contraparte { get; }

    private TransacaoParaModelo(IdTransacao id, DateOnly data, Reais valor, DocumentoMascarado descricao, DocumentoMascarado contraparte)
    {
        Id = id.Value;
        Data = data;
        Valor = valor;
        Descricao = descricao.ConteudoOuVazio;
        Contraparte = contraparte.TemConteudo ? contraparte.Value : null;
    }

    public static TransacaoParaModelo De(Transacao transacao)
    {
        return new TransacaoParaModelo(
            transacao.Id,
            transacao.Data,
            transacao.Valor,
            (DocumentoMascarado)transacao.Descricao,
            (DocumentoMascarado)transacao.Contraparte.Texto);
    }
}
