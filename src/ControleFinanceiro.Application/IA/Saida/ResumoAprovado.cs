using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Globalization;
using System.Text;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>
/// O resumo de uma escrita em duas etapas, em blocos separados por uma linha vazia e com um dado por linha: o usuário o lê
/// no pedido de aprovação da confirmação, e ele volta ao servidor nos argumentos dela.
/// </summary>
internal static class ResumoAprovado
{
    /// <summary>O cabeçalho do bloco da transação da conta.</summary>
    public const string CabecalhoSaida = "Saída";

    // Sempre o LF, e não a quebra do sistema, para o resumo ser o mesmo em qualquer máquina.
    private const string QuebraLinha = "\n";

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

    /// <summary>As linhas da transação; a da contraparte só aparece quando há o que mostrar nela.</summary>
    /// <param name="cabecalho">O que a transação é para o usuário, como uma saída ou uma compra.</param>
    public static IReadOnlyCollection<string> MontarBlocoTransacao(
        DocumentoMascarado cabecalho,
        Reais valor,
        DateOnly data,
        DocumentoMascarado descricao,
        DocumentoMascarado contraparte)
    {
        List<string> linhas = [$"{cabecalho}", $"Valor: {valor}", $"Data: {data.ToStringPtBr()}", MontarLinhaDescricao(descricao)];

        if (contraparte.TemConteudo)
            linhas.Add($"Contraparte: {contraparte}");

        return linhas;
    }

    /// <summary>A descrição sem letra nem dígito sai com um aviso: vazia, deixaria no fim da linha um espaço que o cliente pode aparar.</summary>
    public static string MontarLinhaDescricao(DocumentoMascarado descricao) =>
        $"Descrição: {(descricao.TemConteudo ? descricao : "(sem descrição)")}";

    /// <summary>O resumo já normalizado, com uma linha vazia entre os blocos; o bloco sem linhas fica de fora.</summary>
    public static string JuntarBlocos(params IEnumerable<IReadOnlyCollection<string>> blocos)
    {
        IEnumerable<string> textos = blocos
            .Where(linhas => linhas.Count > 0)
            .Select(linhas => string.Join(QuebraLinha, linhas));

        return Normalizar(string.Join($"{QuebraLinha}{QuebraLinha}", textos));
    }

    /// <summary>
    /// Se o resumo que o usuário aprovou é o calculado. Trocar um espaço por outro ou o tipo da quebra de linha, ou
    /// acrescentar espaços ou quebras nas pontas do texto, não muda o que o usuário leu; juntar, tirar ou alterar uma linha
    /// muda.
    /// </summary>
    /// <param name="calculado">O resumo recalculado, já normalizado; nulo quando a escrita falhou.</param>
    public static bool Confere(string? calculado, string aprovado) =>
        calculado is not null && string.Equals(Normalizar(aprovado), calculado, StringComparison.Ordinal);

    // Só CRLF, LF e CR se equivalem: o ReplaceLineEndings trocaria também outros separadores, como o U+2028.
    private static string Normalizar(string texto)
    {
        string comQuebrasIguais = texto
            .Replace("\r\n", QuebraLinha, StringComparison.Ordinal)
            .Replace("\r", QuebraLinha, StringComparison.Ordinal);

        return string
            .Concat(comQuebrasIguais.Select(c => char.GetUnicodeCategory(c) == UnicodeCategory.SpaceSeparator ? ' ' : c))
            .Trim();
    }

    private static bool EhSeparador(UnicodeCategory categoria)
    {
        return categoria
            is UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.SpaceSeparator;
    }
}
