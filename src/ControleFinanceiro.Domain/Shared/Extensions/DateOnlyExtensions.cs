using ControleFinanceiro.Domain.Shared;

namespace System;

public static class DateOnlyExtensions
{
    extension(DateOnly dateOnly)
    {
        public DateTimeOffset ToLocalDateTimeOffset() => dateOnly.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local);

        /// <summary>
        /// A data no formato curto do pt-BR (dd/MM/aaaa), qualquer que seja a cultura do processo: as mensagens não
        /// dependem de o host configurá-la.
        /// </summary>
        public string ToStringPtBr() => dateOnly.ToString("d", AppDefaults.CulturaPtBr);
    }
}
