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

    /// <summary>A resposta a uma ferramenta local que lançou, no lugar da mensagem da exceção, que pode trazer dado.</summary>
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
    /// <paramref name="destinoSugestoes"/> à medida que o modelo as registra; o relato volta no fim. Falha quando uma
    /// listagem falha, sem outra ida ao modelo, ou quando ele passa do <see cref="AgenteOptions.MaximoIteracoes"/>.
    /// </summary>
    /// <param name="destinoSugestoes">Vem a cada conciliação, para quem chama escolher onde as sugestões ficam.</param>
    public async Task<Result<RelatoConciliacao>> ConciliarAsync(
        MesReferencia mes,
        FerramentasConciliacao ferramentas,
        IDestinoSugestoes destinoSugestoes,
        CancellationToken cancellationToken)
    {
        EstadoConciliacao estado = new();
        RegistrarSugestaoFerramenta registrar = new(estado, mes, ferramentas.PreverVinculo, destinoSugestoes);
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
                AIFunction? ferramenta = oferecidas.GetValueOrDefault(chamada.Name);
                Result<object?> resultado = ferramenta is not null && leitura.Contains(chamada.Name)
                    ? await ListarAsync(ferramenta, mes, estado, cancellationToken)
                    : await ExecutarAsync(ferramenta, new AIFunctionArguments(chamada.Arguments), cancellationToken);
                if (resultado.IsFailure)
                    return Result.Failure<RelatoConciliacao>(resultado.Error);

                mensagens.Add(new ChatMessage(ChatRole.Tool, [new FunctionResultContent(chamada.CallId, resultado.Value)]));
            }
        }

        return Result.Failure<RelatoConciliacao>(
            $"A conciliação passou de {_opcoes.MaximoIteracoes} idas ao modelo sem terminar; as sugestões já entregues ficam.");
    }

    /// <summary>
    /// Chama a listagem do servidor e anota o que ela trouxe. Ela recebe sempre o mês e o ano da conciliação, quaisquer que
    /// sejam os argumentos do modelo. Sem a lista, falha: o modelo a tomaria por um mês sem transações ou sem despesas.
    /// </summary>
    private static Task<Result<object?>> ListarAsync(AIFunction listagem, MesReferencia mes, EstadoConciliacao estado, CancellationToken cancellationToken)
    {
        AIFunctionArguments argumentos = new() { [Tools.Parametros.Mes] = mes.Mes, [Tools.Parametros.Ano] = mes.Ano };

        return ChamadaServidor
            .ChamarAsync(listagem, argumentos, cancellationToken)
            .Check(resultado => estado.AnotarListagem(listagem.Name, ResultadoFerramentaServidor.Ler(resultado)));
    }

    /// <summary>
    /// Executa a ferramenta local pedida, se foi oferecida. A exceção, como a do argumento que não converte, vira uma
    /// resposta fixa, sem a mensagem, e o modelo segue.
    /// </summary>
    private static async Task<Result<object?>> ExecutarAsync(AIFunction? ferramenta, AIFunctionArguments argumentos, CancellationToken cancellationToken)
    {
        if (ferramenta is null)
            return Result.Success<object?>(RespostaFerramentaDesconhecida);

        try
        {
            return Result.Success(await ferramenta.InvokeAsync(argumentos, cancellationToken));
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            return Result.Success<object?>(RespostaFalhaFerramenta);
        }
    }
}
