using ControleFinanceiro.Agente.Vinculacao;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Agente.Cli;

/// <summary>
/// Pergunta no terminal: os resumos vão ao stderr, porque o stdout é só das linhas JSON, e não passam pelo log, que os
/// levaria ao Seq. A resposta vem do teclado.
/// </summary>
public sealed class ConfirmacaoVinculoConsole : IConfirmacaoVinculo
{
    /// <summary>
    /// Quanto a leitura interrompida espera o cancelamento: o Ctrl+C a encerra um pouco antes de cancelar a conciliação.
    /// </summary>
    private static readonly TimeSpan _esperaCancelamento = TimeSpan.FromSeconds(1);

    /// <summary>Com o stderr redirecionado, o usuário não veria a pergunta, e os resumos iriam para um arquivo.</summary>
    public bool PodePerguntar => !Console.IsInputRedirected && !Console.IsErrorRedirected;

    /// <summary>
    /// O que foi digitado antes da pergunta é descartado, para não responder a um resumo que o usuário não leu. O Ctrl+C
    /// interrompe a leitura, que devolve nulo, e cancela a conciliação; o fim da entrada também devolve nulo, e não escolhe
    /// nada.
    /// </summary>
    public async Task<Maybe<OpcaoVinculo>> EscolherAsync(IReadOnlyList<OpcaoVinculo> opcoes, CancellationToken cancellationToken)
    {
        while (Console.KeyAvailable)
            Console.ReadKey(intercept: true);

        await Console.Error.WriteAsync(PerguntaVinculo.Montar(opcoes).AsMemory(), cancellationToken);
        string? resposta = await Console.In.ReadLineAsync(cancellationToken);
        if (resposta is null)
            await Task.Delay(_esperaCancelamento, cancellationToken);

        return PerguntaVinculo.LerResposta(resposta, opcoes);
    }
}
