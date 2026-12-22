using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>
/// Uma conexão do Open Finance, como a sincronização a deixou: o banco, a falha da autorização e os avisos dela, em texto
/// fixo do domínio, e as contas e os cartões sincronizados. Nem o item nem a referência da conexão na fonte.
/// </summary>
public sealed record ConexaoSincronizadaParaModelo : ISaidaModelo
{
    /// <summary>O nome do banco, como no cadastro do cartão.</summary>
    [JsonPropertyName("banco")]
    public string Banco { get; }

    /// <summary>Por que as contas e os cartões não foram lidos, quando a autorização da conexão expirou.</summary>
    [JsonPropertyName("falha")]
    public string? Falha { get; }

    /// <summary>Do consentimento e da atualização da conexão, na ordem; omitido quando não há.</summary>
    [JsonPropertyName("avisos")]
    public IReadOnlyList<string>? Avisos { get; }

    /// <summary>As contas da conexão, na ordem da fonte.</summary>
    [JsonPropertyName("contas")]
    public IReadOnlyList<ContaSincronizadaParaModelo> Contas { get; }

    /// <summary>Os cartões da conexão, na ordem da fonte.</summary>
    [JsonPropertyName("cartoes")]
    public IReadOnlyList<CartaoSincronizadoParaModelo> Cartoes { get; }

    /// <param name="falha">O texto fixo do domínio da autorização expirada; nulo quando ela vale.</param>
    /// <param name="avisos">Os textos fixos do domínio das conferências que falharam.</param>
    private ConexaoSincronizadaParaModelo(
        Banco banco,
        DocumentoMascarado? falha,
        IReadOnlyList<DocumentoMascarado> avisos,
        IReadOnlyList<ContaSincronizadaParaModelo> contas,
        IReadOnlyList<CartaoSincronizadoParaModelo> cartoes)
    {
        Banco = banco.Name;
        Falha = falha;
        Avisos = avisos.Count == 0 ? null : avisos.Select(aviso => (string)aviso).ToArray();
        Contas = contas;
        Cartoes = cartoes;
    }

    public static ConexaoSincronizadaParaModelo De(ConexaoSincronizadaDto conexao)
    {
        DocumentoMascarado[] avisos = new[] { conexao.Consentimento, conexao.Atualizacao }
            .Where(conferencia => conferencia.IsFailure)
            .Select(conferencia => (DocumentoMascarado)conferencia.Error)
            .ToArray();

        return new ConexaoSincronizadaParaModelo(
            conexao.Conexao.Banco,
            LerFalha(conexao.Autorizacao),
            avisos,
            conexao.Contas.Select(ContaSincronizadaParaModelo.De).ToArray(),
            conexao.Cartoes.Select(CartaoSincronizadoParaModelo.De).ToArray());
    }

    private static DocumentoMascarado? LerFalha(Result autorizacao) => autorizacao.IsFailure ? (DocumentoMascarado)autorizacao.Error : null;
}
