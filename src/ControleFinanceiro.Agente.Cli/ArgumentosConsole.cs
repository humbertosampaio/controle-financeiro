using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using System.Globalization;

namespace ControleFinanceiro.Agente.Cli;

/// <summary>O que a linha de comando pediu: o mês e se é para avaliar o agente sobre ele, em vez de conciliá-lo.</summary>
public sealed record ArgumentosConsole(bool EhAvaliacao, MesReferencia Mes)
{
    private const string ComandoAvaliar = "avaliar";
    private const string Uso = $"Uso: ControleFinanceiro.Agente.Cli [{ComandoAvaliar}] <mes> <ano>, com o ano de quatro dígitos";

    /// <summary>O primeiro ano de quatro dígitos: "26" seria o ano 26, um mês vazio que terminaria com sucesso.</summary>
    private const int AnoMinimo = 1000;

    /// <summary>
    /// Lê <c>[avaliar] &lt;mes&gt; &lt;ano&gt;</c>. A falha traz o texto de uso ou, com o mês ou o ano fora da faixa, o motivo.
    /// </summary>
    public static Result<ArgumentosConsole> Ler(IReadOnlyList<string> argumentos)
    {
        bool ehAvaliacao = argumentos.Count == 3 && argumentos[0] == ComandoAvaliar;
        string[] mesAno = argumentos.Skip(ehAvaliacao ? 1 : 0).ToArray();
        if (mesAno.Length != 2 || !LerNumero(mesAno[0], out int mes) || !LerNumero(mesAno[1], out int ano))
            return Result.Failure<ArgumentosConsole>(Uso);

        return MesReferencia
            .Criar(mes, ano)
            .Ensure(mesReferencia => mesReferencia.Ano >= AnoMinimo, Uso)
            .Map(mesReferencia => new ArgumentosConsole(ehAvaliacao, mesReferencia));
    }

    private static bool LerNumero(string texto, out int numero) =>
        int.TryParse(texto, NumberStyles.Integer, CultureInfo.InvariantCulture, out numero);
}
