using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ControleFinanceiro.Domain.Shared.ValueObjects;

/// <summary>
/// A forma de um texto usada para comparar, e não para exibir: aparado, com os espaços repetidos juntos, sem acentos
/// e em maiúsculas.
/// </summary>
public sealed partial class TextoNormalizado : SimpleValueObject<string>
{
    /// <summary>
    /// Quantas palavras diferentes o texto traz. A palavra é uma sequência de letras e dígitos: a pontuação separa duas
    /// palavras, como o espaço.
    /// </summary>
    public int QuantidadePalavras => ObterPalavras().Count;

    private TextoNormalizado(string value) : base(value)
    {
    }

    /// <param name="texto">Nulo vira um texto vazio, assim como o texto feito só de espaços ou de acentos soltos.</param>
    public static TextoNormalizado Criar(string? texto)
    {
        string espacosUnicos = string.Join(' ', (texto ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        string semAcentos = string.Concat(espacosUnicos
            .Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));

        return new TextoNormalizado(semAcentos.ToUpperInvariant().Normalize(NormalizationForm.FormC));
    }

    /// <summary>Se o texto traz o outro inteiro, em qualquer posição.</summary>
    public bool Contem(TextoNormalizado outro) => Value.Contains(outro, StringComparison.Ordinal);

    /// <summary>
    /// Se o texto traz todas as palavras do outro (<see cref="QuantidadePalavras"/>), inteiras e em qualquer ordem, mesmo
    /// com outras no meio. O texto sem palavras está em qualquer um.
    /// </summary>
    public bool ContemPalavras(TextoNormalizado outro) => outro.ObterPalavras().IsSubsetOf(ObterPalavras());

    private HashSet<string> ObterPalavras()
    {
        return Palavra()
            .Matches(Value)
            .Select(palavra => palavra.Value)
            .ToHashSet();
    }

    public static explicit operator TextoNormalizado(string? texto) => Criar(texto);

    public static explicit operator TextoNormalizado(TextoObrigatorio texto) => Criar(texto);

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Palavra();
}
