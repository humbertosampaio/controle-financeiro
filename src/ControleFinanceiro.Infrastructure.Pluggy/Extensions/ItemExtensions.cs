using Pluggy.SDK.Model;

namespace ControleFinanceiro.Infrastructure.Pluggy.Extensions;

/// <summary>O item da Pluggy, que é uma conexão do usuário num banco.</summary>
internal static class ItemExtensions
{
    /// <summary>O <c>executionStatus</c> da atualização que terminou sem alguns produtos; o item fica <c>UPDATED</c>.</summary>
    private const string ExecucaoSucessoParcial = "PARTIAL_SUCCESS";

    /// <summary>O <c>executionStatus</c> da primeira atualização depois de o consentimento vencer.</summary>
    private const string ExecucaoAutorizacaoExpirada = "USER_AUTHORIZATION_EXPIRED";

    extension(Item item)
    {
        /// <summary>O dia em Brasília em que o consentimento vence; vazio quando a Pluggy não o informa.</summary>
        public DateOnly? ConsentimentoVenceEm =>
            item.ConsentExpiresAt is DateTime vencimento ? DatasPluggy.ObterDataBrasilia(vencimento) : null;

        /// <summary>A última atualização terminou, mas sem alguns dados.</summary>
        public bool AtualizacaoParcial => item.ExecutionStatus == ExecucaoSucessoParcial;

        /// <summary>A última atualização encontrou o consentimento vencido.</summary>
        public bool AutorizacaoExpirada => item.ExecutionStatus == ExecucaoAutorizacaoExpirada;
    }
}
