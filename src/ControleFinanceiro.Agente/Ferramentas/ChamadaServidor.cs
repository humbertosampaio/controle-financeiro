using CSharpFunctionalExtensions;
using Microsoft.Extensions.AI;

namespace ControleFinanceiro.Agente.Ferramentas;

/// <summary>
/// A chamada que o agente faz a uma ferramenta do servidor. A que lança dentro do servidor chega como resultado, e quem o
/// lê a reconhece (<see cref="ResultadoFerramentaServidor"/>).
/// </summary>
public static class ChamadaServidor
{
    /// <summary>
    /// O resultado da ferramenta. A exceção da chamada, como a do servidor que caiu, vira falha com o nome do tipo dela e
    /// sem a mensagem, que pode trazer dado; o cancelamento se propaga.
    /// </summary>
    public static async Task<Result<object?>> ChamarAsync(AIFunction ferramenta, AIFunctionArguments argumentos, CancellationToken cancellationToken)
    {
        try
        {
            return Result.Success(await ferramenta.InvokeAsync(argumentos, cancellationToken));
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            return Result.Failure<object?>(
                $"A chamada da ferramenta {ferramenta.Name} ao servidor MCP falhou ({excecao.GetType().Name}); veja o log do servidor.");
        }
    }
}
