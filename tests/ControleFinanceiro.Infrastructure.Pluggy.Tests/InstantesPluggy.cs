namespace ControleFinanceiro.Infrastructure.Pluggy.Tests;

/// <summary>Os instantes como a Pluggy os manda: em UTC, com hora.</summary>
internal static class InstantesPluggy
{
    /// <summary>O instante em UTC da hora de Brasília (UTC−3) no dia: 23h de Brasília já é o dia seguinte em UTC.</summary>
    public static DateTime ObterEmBrasilia(DateOnly dia, int hora, int minuto) =>
        dia.ToDateTime(new TimeOnly(hora, minuto), DateTimeKind.Utc).AddHours(3);

    /// <summary>A data pura, às 00:00 UTC, como o vencimento e o fechamento da fatura.</summary>
    public static DateTime ObterMeiaNoiteUtc(DateOnly dia) => dia.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
}
