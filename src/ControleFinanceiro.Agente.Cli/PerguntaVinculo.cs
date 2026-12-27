using ControleFinanceiro.Agente.Vinculacao;
using CSharpFunctionalExtensions;
using System.Globalization;
using System.Text;

namespace ControleFinanceiro.Agente.Cli;

/// <summary>O texto da pergunta de qual despesa vincular e a leitura da resposta, sem tocar no console.</summary>
public static class PerguntaVinculo
{
    /// <summary>
    /// As opções numeradas a partir de 1, uma por linha, e o pedido do número. O resumo sai sem os caracteres que mudam o que
    /// se vê no terminal sem aparecer: ele traz a descrição do lançamento, que vem do banco.
    /// </summary>
    public static string Montar(IEnumerable<OpcaoVinculo> opcoes)
    {
        IEnumerable<string> linhas = opcoes.Select((opcao, indice) => $"  {indice + 1}. {RemoverCaracteresInvisiveis(opcao.Resumo)}");

        return string.Join(
            Environment.NewLine,
            [string.Empty, "Qual destes vínculos gravar?", .. linhas, "Número da opção, ou Enter para nenhuma: "]);
    }

    /// <summary>A opção do número respondido. Nenhuma com a resposta vazia, que não é um número ou fora da lista.</summary>
    /// <param name="resposta">A linha digitada, ou nulo quando a leitura foi interrompida.</param>
    public static Maybe<OpcaoVinculo> LerResposta(string? resposta, IReadOnlyList<OpcaoVinculo> opcoes)
    {
        bool ehOpcao = int.TryParse(resposta?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int numero)
            && numero >= 1
            && numero <= opcoes.Count;

        return ehOpcao ? opcoes[numero - 1] : Maybe<OpcaoVinculo>.None;
    }

    private static string RemoverCaracteresInvisiveis(string texto) => string.Concat(texto.EnumerateRunes().Where(EhVisivel));

    /// <summary>
    /// Fora os de controle, como o que começa uma sequência do terminal, os de formatação, como o que inverte a direção do
    /// texto, e os separadores de linha.
    /// </summary>
    private static bool EhVisivel(Rune caractere)
    {
        return Rune.GetUnicodeCategory(caractere)
            is not (UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator);
    }
}
