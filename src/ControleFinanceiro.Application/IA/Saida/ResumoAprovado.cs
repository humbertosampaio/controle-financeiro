using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Globalization;
using System.Text;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>
/// O resumo em uma frase de uma escrita em duas etapas: o usuário o lê no pedido de aprovação da confirmação, e ele volta
/// ao servidor nos argumentos dela.
/// </summary>
internal static class ResumoAprovado
{
    /// <summary>
    /// O texto livre numa linha só e com os documentos mascarados, para ele não simular outro campo do resumo. A máscara
    /// vem antes e depois da limpeza, que tira caracteres e junta os vizinhos: antes, para o documento que ela colaria a
    /// outro dígito; depois, para o que um caractere invisível partia.
    /// </summary>
    public static DocumentoMascarado MascararEmUmaLinha(TextoObrigatorio? texto)
    {
        StringBuilder linha = new();
        bool anteriorEhSeparador = false;

        foreach (Rune caractere in DocumentoMascarado.Criar(texto?.Value).Value.EnumerateRunes())
        {
            UnicodeCategory categoria = Rune.GetUnicodeCategory(caractere);

            // Sai sem deixar espaço, como o que inverte a direção do texto e o espaço de largura zero.
            if (categoria is UnicodeCategory.Format)
                continue;

            bool ehSeparador = EhSeparador(categoria);

            if (!ehSeparador)
                linha.Append(caractere.ToString());
            else if (!anteriorEhSeparador)
                linha.Append(' ');

            anteriorEhSeparador = ehSeparador;
        }

        return (DocumentoMascarado)linha.ToString();
    }

    /// <summary>
    /// O texto com espaços comuns e sem espaços nas pontas: o cliente pode trocar um espaço por outro ao devolvê-lo.
    /// </summary>
    public static string Normalizar(string texto)
    {
        string comEspacosComuns = string.Concat(texto.Select(c => char.GetUnicodeCategory(c) == UnicodeCategory.SpaceSeparator ? ' ' : c));
        return comEspacosComuns.Trim();
    }

    /// <summary>
    /// Se o resumo que o usuário aprovou é o calculado. Trocar um espaço por outro, ou acrescentar espaços nas pontas, não
    /// muda o que o usuário leu.
    /// </summary>
    /// <param name="calculado">O resumo recalculado, já normalizado; nulo quando a escrita falhou.</param>
    public static bool Confere(string? calculado, string aprovado) =>
        calculado is not null && string.Equals(Normalizar(aprovado), calculado, StringComparison.Ordinal);

    private static bool EhSeparador(UnicodeCategory categoria)
    {
        return categoria
            is UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.SpaceSeparator;
    }
}
