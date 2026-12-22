namespace ControleFinanceiro.Worker.OpenFinance;

/// <summary>A seção <c>SincronizacaoDiaria</c> da configuração.</summary>
public sealed record SincronizacaoDiariaOptions
{
    public const string Secao = "SincronizacaoDiaria";

    /// <summary>
    /// O usuário em nome de quem o worker sincroniza, o mesmo do <c>Mcp:IdUsuario</c>. Fica nos User Secrets do worker:
    /// não é segredo, mas é do usuário real.
    /// </summary>
    public Guid IdUsuario { get; init; }

    /// <summary>
    /// A espera entre uma sincronização e a seguinte. Ler mais de uma vez por dia não traz nada novo: o MeuPluggy atualiza
    /// a cada 24 h e não deixa forçar.
    /// </summary>
    public TimeSpan Intervalo { get; init; } = TimeSpan.FromHours(24);
}
