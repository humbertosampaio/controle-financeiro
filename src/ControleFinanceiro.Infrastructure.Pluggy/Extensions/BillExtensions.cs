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

        /// <summary>O total que o banco cobrou, em centavos exatos; vazio quando a Pluggy não o informa.</summary>
        public Reais? TotalCobrado => fatura.TotalAmount is double total ? ValoresPluggy.ObterReais(total) : null;

        /// <summary>
        /// Verdadeiro quando a fatura fechou dentro do período, contando as duas pontas, ou quando a Pluggy não informa o
        /// fechamento: sem ele, não há como dizer que ela fechou fora.
        /// </summary>
        public bool FechouEm(Periodo periodo) => fatura.DataFechamento is not DateOnly fechamento || periodo.Contem(fechamento);

        /// <summary>
        /// Verdadeiro quando a fatura começou antes do início do período: a anterior dela nas <paramref name="faturas"/>,
        /// a de maior fechamento antes do dela, fechou antes da véspera do início. Falso quando a fatura não tem
        /// fechamento ou quando nenhuma das <paramref name="faturas"/> fechou antes dela.
        /// </summary>
        public bool ComecouAntes(Periodo periodo, IEnumerable<Bill> faturas)
        {
            if (fatura.DataFechamento is not DateOnly fechamento)
                return false;

            DateOnly? fechamentoAnterior = faturas
                .Select(f => f.DataFechamento)
                .Where(f => f < fechamento)
                .Max();

            return fechamentoAnterior < periodo.VesperaInicio;
        }
    }
}
