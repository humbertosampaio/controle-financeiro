using ControleFinanceiro.Agente.Ferramentas;
using ControleFinanceiro.Agente.Options;
using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace ControleFinanceiro.Agente.Conversa;

/// <summary>
/// O loop de ferramentas de uma conciliação: manda a conversa ao modelo, executa as ferramentas que ele pede e devolve o
/// resultado a ele, até a resposta sem chamada. Só as listagens do servidor e as ferramentas locais são oferecidas e
/// executadas. É o único tipo do agente que fala com o modelo.
/// </summary>
public sealed class ConversaConciliacao
{
    /// <summary>A resposta a uma ferramenta que não foi oferecida: nada é executado.</summary>
    private const string RespostaFerramentaDesconhecida = "Ferramenta desconhecida: nada foi executado.";

    /// <summary>A resposta a uma ferramenta que lançou, no lugar da mensagem da exceção, que pode trazer dado.</summary>
    private const string RespostaFalhaFerramenta = "A ferramenta falhou. Siga com as demais transações.";

    private readonly IChatClient _chatClient;
    private readonly AgenteOptions _opcoes;

    public ConversaConciliacao(IChatClient chatClient, IOptions<AgenteOptions> opcoes)
    {
        _chatClient = chatClient;
        _opcoes = opcoes.Value;
    }

    /// <summary>
    /// Concilia o mês com as <paramref name="ferramentas"/> do servidor. As sugestões aceitas vão ao
    /// <paramref name="destinoSugestoes"/> à medida que o modelo as registra; o relato volta no fim. Falha quando o modelo
    /// passa do <see cref="AgenteOptions.MaximoIteracoes"/>.
    /// </summary>
    /// <param name="destinoSugestoes">Vem a cada conciliação, para quem chama escolher onde as sugestões ficam.</param>
    public async Task<Result<RelatoConciliacao>> ConciliarAsync(
        MesReferencia mes,
        FerramentasConciliacao ferramentas,
        IDestinoSugestoes destinoSugestoes,
        CancellationToken cancellationToken)
    {
        EstadoConciliacao estado = new();
        RegistrarSugestaoFerramenta registrar = new(estado, ferramentas.PreverVinculo, destinoSugestoes);
        Dictionary<string, AIFunction> oferecidas = ferramentas.Leitura
            .Concat(registrar.Funcoes)
            .ToDictionary(ferramenta => ferramenta.Name);
        HashSet<string> leitura = ferramentas.Leitura.Select(ferramenta => ferramenta.Name).ToHashSet();

        ChatOptions opcoesChat = new() { Tools = oferecidas.Values.ToList<AITool>() };
        List<ChatMessage> mensagens =
        [
            new(ChatRole.System, InstrucoesConciliacao.Sistema),
            new(ChatRole.User, InstrucoesConciliacao.Inicial(mes)),
        ];
        long tokensEntrada = 0;
        long tokensSaida = 0;

        for (int iteracao = 0; iteracao < _opcoes.MaximoIteracoes; iteracao++)
        {
            ChatResponse resposta = await _chatClient.GetResponseAsync(mensagens, opcoesChat, cancellationToken);
            tokensEntrada += resposta.Usage?.InputTokenCount ?? 0;
            tokensSaida += resposta.Usage?.OutputTokenCount ?? 0;
            mensagens.AddRange(resposta.Messages);

            FunctionCallContent[] chamadas = resposta.Messages
                .SelectMany(mensagem => mensagem.Contents)
                .OfType<FunctionCallContent>()
                .ToArray();
            if (chamadas.Length == 0)
                return estado.Relatar(new UsoTokens(tokensEntrada, tokensSaida));

            foreach (FunctionCallContent chamada in chamadas)
            {
                bool ehLeitura = leitura.Contains(chamada.Name);
                AIFunctionArguments argumentos = ehLeitura
                    ? new AIFunctionArguments { [Tools.Parametros.Mes] = mes.Mes, [Tools.Parametros.Ano] = mes.Ano }
                    : new AIFunctionArguments(chamada.Arguments);

                object? resultado = await ExecutarAsync(oferecidas.GetValueOrDefault(chamada.Name), argumentos, cancellationToken);
                if (ehLeitura)
                    estado.AnotarListagem(chamada.Name, ResultadoFerramentaServidor.Ler(resultado));

                mensagens.Add(new ChatMessage(ChatRole.Tool, [new FunctionResultContent(chamada.CallId, resultado)]));
            }
        }

        return Result.Failure<RelatoConciliacao>(
            $"A conciliação passou de {_opcoes.MaximoIteracoes} idas ao modelo sem terminar; as sugestões já entregues ficam.");
    }

    /// <summary>
    /// Executa a ferramenta pedida, se foi oferecida. As listagens recebem sempre o mês e o ano da conciliação, quaisquer
    /// que sejam os argumentos do modelo. A exceção vira uma resposta fixa, sem a mensagem.
    /// </summary>
    private static async Task<object?> ExecutarAsync(AIFunction? ferramenta, AIFunctionArguments argumentos, CancellationToken cancellationToken)
    {
        if (ferramenta is null)
            return RespostaFerramentaDesconhecida;

        try
        {
            return await ferramenta.InvokeAsync(argumentos, cancellationToken);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            return RespostaFalhaFerramenta;
        }
    }
}
