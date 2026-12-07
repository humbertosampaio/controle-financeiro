namespace ControleFinanceiro.Observabilidade.Tests;

/// <summary>
/// As classes que sobem o log pelo <c>AddLogging</c>, que troca o <see cref="Serilog.Log.Logger"/> global: em paralelo,
/// uma fecharia o logger da outra.
/// </summary>
[CollectionDefinition(Nome)]
public sealed class LogGlobalCollection
{
    public const string Nome = "Log global";
}
