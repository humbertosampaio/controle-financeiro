using ControleFinanceiro.Domain.Shared.ValueObjects;
using Pluggy.SDK.Model;

namespace ControleFinanceiro.Infrastructure.Pluggy.Extensions;

/// <summary>
/// A fatura da Pluggy. O <c>dueDate</c> e o <c>billClosingDate</c> são datas puras, às 00:00 UTC: o dia é o de UTC, e
/// não o de Brasília.
/// </summary>
internal static class BillExtensions
{
    extension(Bill fatura)
    {
        /// <summary>O dia do vencimento; vazio quando a Pluggy não o informa.</summary>
        public DateOnly? DataVencimento => fatura.DueDate is DateTime vencimento ? DateOnly.FromDateTime(vencimento) : null;

        /// <summary>O dia do fechamento; vazio quando a Pluggy não o informa.</summary>
        public DateOnly? DataFechamento => fatura.BillClosingDate is DateTime fechamento ? DateOnly.FromDateTime(fechamento) : null;

        /// <summary>Verdadeiro quando a fatura fechou antes do início do período.</summary>
        public bool FechouAntes(Periodo periodo) => fatura.DataFechamento < periodo.Inicio;
    }
}
