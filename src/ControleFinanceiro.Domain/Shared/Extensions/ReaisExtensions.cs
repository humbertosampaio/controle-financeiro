using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Shared.Extensions;

public static class ReaisExtensions
{
    extension<TSource>(IEnumerable<TSource> source)
    {
        /// <summary>
        /// Soma os valores não negativos da sequência, sem sair do <see cref="ReaisNaoNegativo"/>: a soma deles nunca é
        /// negativa, e a sequência vazia soma zero.
        /// </summary>
        public ReaisNaoNegativo Sum(Func<TSource, ReaisNaoNegativo> selector) => (ReaisNaoNegativo)Enumerable.Sum(source, item => selector(item));

        /// <summary>Soma os valores com sinal da sequência, sem sair do <see cref="Reais"/>; a sequência vazia soma zero.</summary>
        public Reais Sum(Func<TSource, Reais> selector) => Enumerable.Sum(source, item => selector(item));
    }
}
