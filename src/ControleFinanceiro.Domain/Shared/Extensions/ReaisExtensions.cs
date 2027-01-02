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

    extension(IEnumerable<ReaisNaoNegativo> valores)
    {
        /// <summary>
        /// O valor do meio da sequência ordenada; com uma quantidade par, a média dos dois do meio, arredondada para centavos.
        /// </summary>
        /// <exception cref="InvalidOperationException">Quando a sequência está vazia, que não tem valor do meio.</exception>
        public ReaisNaoNegativo Mediana()
        {
            ReaisNaoNegativo[] ordenados = valores.Order().ToArray();
            if (ordenados.Length == 0)
                throw new InvalidOperationException("A sequência vazia não tem mediana.");

            int meio = ordenados.Length / 2;

            return int.IsOddInteger(ordenados.Length)
                ? ordenados[meio]
                : (ReaisNaoNegativo)((ordenados[meio - 1] + ordenados[meio]) / 2);
        }
    }
}
