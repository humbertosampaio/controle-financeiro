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

    /// <summary>
    /// O texto só com as letras e os dígitos, juntos: <c>A.B.C.</c>, <c>A B C</c> e <c>ABC</c> dão o mesmo, porque cada banco
    /// escreve de um jeito.
    /// </summary>
    public TextoNormalizado SemSeparadores => new(string.Concat(ListarPalavras()));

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

    /// <summary>
    /// Se o texto traz, em palavras inteiras e seguidas, o outro sem contar os separadores (<see cref="SemSeparadores"/>):
    /// <c>PIX A.B.C.</c> traz <c>ABC</c>, e <c>ABCD</c> não. O texto sem palavras não está em nenhum.
    /// </summary>
    public bool ContemSequencia(TextoNormalizado outro)
    {
        string sequencia = outro.SemSeparadores;
        string[] palavras = ListarPalavras();

        return sequencia.Length > 0
            && Enumerable.Range(start: 0, palavras.Length).Any(inicio => FormamSequencia(palavras.AsSpan(inicio), sequencia));
    }

    /// <summary>Se as primeiras palavras, juntas, dão a sequência inteira, sem sobrar parte de nenhuma.</summary>
    private static bool FormamSequencia(ReadOnlySpan<string> palavras, ReadOnlySpan<char> sequencia)
    {
        foreach (string palavra in palavras)
        {
            if (!sequencia.StartsWith(palavra, StringComparison.Ordinal))
                return false;

            sequencia = sequencia[palavra.Length..];

            if (sequencia.IsEmpty)
                return true;
        }

        return false;
    }

    private HashSet<string> ObterPalavras() => ListarPalavras().ToHashSet();

    /// <summary>As palavras na ordem do texto, com as repetidas.</summary>
    private string[] ListarPalavras()
    {
        return Palavra()
            .Matches(Value)
            .Select(palavra => palavra.Value)
            .ToArray();
    }

    public static explicit operator TextoNormalizado(string? texto) => Criar(texto);

    public static explicit operator TextoNormalizado(TextoObrigatorio texto) => Criar(texto);

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Palavra();
}
