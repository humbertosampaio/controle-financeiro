using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>O que o modelo vê de um beneficiário: quem ele é e como aparece nas transações.</summary>
public sealed record BeneficiarioParaModelo : ISaidaModelo
{
    /// <summary>Vazio quando não sobrou letra nem dígito nele.</summary>
    [JsonPropertyName("nome")]
    public string Nome { get; }

    /// <summary>Sem os que ficaram sem letra nem dígito e sem repetir os que ficaram iguais depois da máscara.</summary>
    [JsonPropertyName("aliases")]
    public IReadOnlyList<string> Aliases { get; }

    private BeneficiarioParaModelo(DocumentoMascarado nome, IReadOnlyList<DocumentoMascarado> aliases)
    {
        Nome = nome.ConteudoOuVazio;
        Aliases = aliases
            .Where(alias => alias.TemConteudo)
            .Select(alias => alias.Value)
            .Distinct()
            .ToArray();
    }

    public static BeneficiarioParaModelo De(Beneficiario beneficiario)
    {
        return new BeneficiarioParaModelo(
            (DocumentoMascarado)beneficiario.Nome,
            beneficiario.Aliases.Select(alias => (DocumentoMascarado)alias.Alias.TextoOriginal).ToArray());
    }
}
