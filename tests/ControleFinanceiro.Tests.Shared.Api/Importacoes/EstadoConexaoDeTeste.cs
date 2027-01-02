using Pluggy.SDK.Model;

namespace ControleFinanceiro.Tests.Shared.Api.Importacoes;

/// <summary>Como a Pluggy simulada informa o item da primeira conexão: a situação, a execução e o consentimento.</summary>
/// <param name="ExecutionStatus">O texto do <c>executionStatus</c> da última atualização.</param>
/// <param name="ConsentimentoVenceEm">O dia de Brasília em que o consentimento vence; vazio quando a Pluggy não o informa.</param>
public sealed record class EstadoConexaoDeTeste(ItemStatus Status, string ExecutionStatus, DateOnly? ConsentimentoVenceEm)
{
    /// <summary>O <c>executionStatus</c> da atualização que terminou com todos os dados.</summary>
    public const string ExecucaoSucesso = "SUCCESS";

    /// <summary>Atualizada com todos os dados, sem vencimento do consentimento informado.</summary>
    public static EstadoConexaoDeTeste Atualizada { get; } = new(ItemStatus.UPDATED, ExecucaoSucesso, ConsentimentoVenceEm: null);
}
