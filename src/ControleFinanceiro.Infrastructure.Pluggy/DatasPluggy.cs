namespace ControleFinanceiro.Infrastructure.Pluggy;

/// <summary>
/// As datas da Pluggy vêm em UTC, com hora: a data de uma transação às 21h de Brasília já é o dia seguinte em UTC. O
/// dia certo é o de Brasília, que está em UTC−3 o ano todo desde o fim do horário de verão, em 2019.
/// </summary>
internal static class DatasPluggy
{
    private static readonly TimeSpan _fusoBrasilia = TimeSpan.FromHours(-3);

    /// <summary>O dia em Brasília do instante em UTC.</summary>
    public static DateOnly ObterDataBrasilia(DateTime instanteUtc) => DateOnly.FromDateTime(instanteUtc.Add(_fusoBrasilia));
}
