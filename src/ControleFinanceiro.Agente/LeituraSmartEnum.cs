using Ardalis.SmartEnum;
using CSharpFunctionalExtensions;
using System.Globalization;

namespace ControleFinanceiro.Agente;

/// <summary>
/// Lê um SmartEnum pelo nome que o modelo escreveu ou que o dono configurou, sem diferenciar maiúsculas nem acentos:
/// "media" e "Média" valem igual, porque a grafia não muda o que se quis dizer.
/// </summary>
public static class LeituraSmartEnum
{
    private const CompareOptions SemCaixaNemAcento = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    public static Maybe<T> LerPeloNome<T>(string? nome)
        where T : SmartEnum<T>
    {
        return SmartEnum<T>.List.TryFirst(item =>
            string.Compare(item.Name, nome, CultureInfo.InvariantCulture, SemCaixaNemAcento) == 0);
    }
}
