using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using System.Globalization;

namespace ControleFinanceiro.Agente.Cli;

/// <summary>
/// O que a linha de comando pediu: se é para avaliar o agente, em vez de conciliar, e o período. Os dias dele são de meses
/// inteiros, e a conciliação é sempre de um mês só.
/// </summary>
public sealed record ArgumentosConsole(bool EhAvaliacao, Periodo Periodo)
{
    private const string ComandoAvaliar = "avaliar";
    private const string Programa = "ControleFinanceiro.Agente.Cli";
    private const string Uso =
        $"Uso: {Programa} <mes> <ano> ou {Programa} {ComandoAvaliar} <mes> <ano> [<mesFinal> <anoFinal>], com os anos de quatro dígitos";

    /// <summary>O mês e o ano.</summary>
    private const int QuantidadeNumerosMes = 2;

    /// <summary>O mês e o ano do início e os do fim.</summary>
    private const int QuantidadeNumerosPeriodo = 4;

    /// <summary>O primeiro ano de quatro dígitos: "26" seria o ano 26, um mês vazio que terminaria com sucesso.</summary>
    private const int AnoMinimo = 1000;

    /// <summary>
    /// Lê <c>&lt;mes&gt; &lt;ano&gt;</c> ou <c>avaliar &lt;mes&gt; &lt;ano&gt; [&lt;mesFinal&gt; &lt;anoFinal&gt;]</c>. A
    /// falha traz o texto de uso ou, com o mês ou o ano fora da faixa ou o período invertido, o motivo.
    /// </summary>
    public static Result<ArgumentosConsole> Ler(IReadOnlyList<string> argumentos)
    {
        bool ehAvaliacao = argumentos.Count > 0 && argumentos[0] == ComandoAvaliar;
        string[] numeros = argumentos.Skip(ehAvaliacao ? 1 : 0).ToArray();
        bool quantidadeEhAceita = numeros.Length == QuantidadeNumerosMes || (ehAvaliacao && numeros.Length == QuantidadeNumerosPeriodo);
        if (!quantidadeEhAceita)
            return Result.Failure<ArgumentosConsole>(Uso);

        return LerMes(numeros[0], numeros[1])
            .Bind(primeiroMes => LerMes(numeros[^2], numeros[^1]).Bind(ultimoMes => Periodo.Criar(primeiroMes.Inicio, ultimoMes.Fim)))
            .Map(periodo => new ArgumentosConsole(ehAvaliacao, periodo));
    }

    private static Result<MesReferencia> LerMes(string textoMes, string textoAno)
    {
        if (!LerNumero(textoMes, out int mes) || !LerNumero(textoAno, out int ano))
            return Result.Failure<MesReferencia>(Uso);

        return MesReferencia
            .Criar(mes, ano)
            .Ensure(mesReferencia => mesReferencia.Ano >= AnoMinimo, Uso);
    }

    private static bool LerNumero(string texto, out int numero) =>
        int.TryParse(texto, NumberStyles.Integer, CultureInfo.InvariantCulture, out numero);
}
