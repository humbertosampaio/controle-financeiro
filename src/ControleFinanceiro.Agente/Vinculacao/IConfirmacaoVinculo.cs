using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Agente.Vinculacao;

/// <summary>Como o host pergunta ao usuário qual despesa vincular a uma transação. A decisão é dele, e nunca do modelo.</summary>
public interface IConfirmacaoVinculo
{
    /// <summary>Falso quando não há quem responda, como com a entrada redirecionada: as sugestões ficam pendentes.</summary>
    bool PodePerguntar { get; }

    /// <summary>
    /// Mostra o resumo de cada opção e devolve a escolhida, ou nenhuma quando o usuário não escolhe ou responde algo que não
    /// é uma delas.
    /// </summary>
    Task<Maybe<OpcaoVinculo>> EscolherAsync(IReadOnlyList<OpcaoVinculo> opcoes, CancellationToken cancellationToken);
}
