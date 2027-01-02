using ControleFinanceiro.Agente.Vinculacao;
using CSharpFunctionalExtensions;
using System.Globalization;
using System.Text;

namespace ControleFinanceiro.Agente.Cli;

/// <summary>O texto da pergunta de qual despesa vincular e a leitura da resposta, sem tocar no console.</summary>
public static class PerguntaVinculo
{
    /// <summary>
    /// As opções numeradas a partir de 1, com uma linha vazia antes de cada uma, e o pedido do número. O resumo mantém as
    /// linhas, recuadas para nenhuma parecer outra opção, e sai sem os caracteres que mudam o que se vê no terminal sem
    /// aparecer: ele traz a descrição do lançamento, que vem do banco.
    /// </summary>
    public static string Montar(IEnumerable<OpcaoVinculo> opcoes)
    {
        IEnumerable<string> blocos = opcoes.Select((opcao, indice) => MontarOpcao(indice + 1, opcao));
        string linhaVazia = Environment.NewLine + Environment.NewLine;

        return Environment.NewLine
            + string.Join(linhaVazia, ["Qual destes vínculos gravar?", .. blocos, "Número da opção, ou Enter para nenhuma: "]);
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

    /// <summary>O número na primeira linha do resumo e as seguintes alinhadas a ela.</summary>
    private static string MontarOpcao(int numero, OpcaoVinculo opcao)
    {
        string prefixo = $"  {numero}. ";
        string recuo = new(' ', prefixo.Length);
        string[] linhas = opcao.Resumo.Split('\n').Select(RemoverCaracteresInvisiveis).ToArray();
        IEnumerable<string> linhasSeguintes = linhas.Skip(1).Select(linha => linha.Length == 0 ? linha : recuo + linha);

        return string.Join(Environment.NewLine, [prefixo + linhas[0], .. linhasSeguintes]);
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
