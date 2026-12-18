using Pluggy.SDK.Model;

namespace ControleFinanceiro.Infrastructure.Pluggy.Extensions;

/// <summary>O item da Pluggy, que é uma conexão do usuário num banco.</summary>
internal static class ItemExtensions
{
    extension(Item item)
    {
        /// <summary>O dia em Brasília em que o consentimento vence; vazio quando a Pluggy não o informa.</summary>
        public DateOnly? ConsentimentoVenceEm =>
            item.ConsentExpiresAt is DateTime vencimento ? DatasPluggy.ObterDataBrasilia(vencimento) : null;
    }
}
