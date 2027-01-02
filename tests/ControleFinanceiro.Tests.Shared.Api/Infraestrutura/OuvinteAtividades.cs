using System.Collections.Concurrent;
using System.Diagnostics;

namespace ControleFinanceiro.Tests.Shared.Api.Infraestrutura;

/// <summary>Os spans de uma fonte, ouvidos direto do <see cref="ActivitySource"/>, sem exportador.</summary>
public static class OuvinteAtividades
{
    /// <summary>
    /// Guarda em <paramref name="spans"/> cada span da fonte <paramref name="nomeFonte"/>, ao terminar, até o ouvinte
    /// devolvido ser descartado.
    /// </summary>
    public static ActivityListener Ouvir(string nomeFonte, ConcurrentQueue<Activity> spans)
    {
        ActivityListener ouvinte = new()
        {
            ShouldListenTo = fonte => fonte.Name == nomeFonte,
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = spans.Enqueue,
        };
        ActivitySource.AddActivityListener(ouvinte);

        return ouvinte;
    }
}
