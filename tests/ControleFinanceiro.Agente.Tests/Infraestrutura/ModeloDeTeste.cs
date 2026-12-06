using Microsoft.Extensions.AI;
using NSubstitute;

namespace ControleFinanceiro.Agente.Tests.Infraestrutura;

/// <summary>
/// Um <see cref="IChatClient"/> roteirizado: devolve as respostas na ordem e guarda uma cópia das mensagens de cada ida,
/// porque a conversa segue acrescentando à mesma lista.
/// </summary>
internal sealed class ModeloDeTeste
{
    public ModeloDeTeste(params ChatResponse[] respostas)
    {
        Cliente = Substitute.For<IChatClient>();
        Cliente
            .GetResponseAsync(
                Arg.Do<IEnumerable<ChatMessage>>(mensagens => Enviadas.Add(mensagens.ToArray())),
                Arg.Do<ChatOptions?>(opcoes => Opcoes.Add(opcoes)),
                Arg.Any<CancellationToken>())
            .Returns(respostas[0], respostas[1..]);
    }

    public IChatClient Cliente { get; }

    /// <summary>As mensagens de cada ida ao modelo, na ordem.</summary>
    public List<ChatMessage[]> Enviadas { get; } = [];

    public List<ChatOptions?> Opcoes { get; } = [];

    /// <summary>Os resultados de ferramenta que voltaram ao modelo, de todas as idas.</summary>
    public IEnumerable<FunctionResultContent> ResultadosDevolvidos =>
        Enviadas.LastOrDefault()?.SelectMany(mensagem => mensagem.Contents).OfType<FunctionResultContent>() ?? [];

    /// <summary>Uma resposta que pede as ferramentas, cada uma com os seus argumentos.</summary>
    public static ChatResponse Chamando(params (string Nome, Dictionary<string, object?> Argumentos)[] chamadas)
    {
        AIContent[] conteudos = chamadas
            .Select(chamada => (AIContent)new FunctionCallContent(Guid.NewGuid().ToString(), chamada.Nome, chamada.Argumentos))
            .ToArray();

        return new ChatResponse(new ChatMessage(ChatRole.Assistant, conteudos));
    }

    /// <summary>A resposta sem chamada, que encerra a conversa.</summary>
    public static ChatResponse Concluindo() => new(new ChatMessage(ChatRole.Assistant, "Concluído"));
}
