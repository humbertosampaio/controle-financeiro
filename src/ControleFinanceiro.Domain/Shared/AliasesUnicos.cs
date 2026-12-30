using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Shared;

/// <summary>A regra de cada alias apontar para um agregado só, igual para os beneficiários e para as categorias.</summary>
internal static class AliasesUnicos
{
    /// <summary>Verdadeiro quando um alias está em mais de um agregado.</summary>
    /// <param name="aliasesPorAgregado">
    /// Os aliases de cada agregado. O repetido dentro do mesmo agregado não conta, pois continua a apontar para ele.
    /// </param>
    public static bool ExisteAliasRepetido(IEnumerable<IEnumerable<Alias>> aliasesPorAgregado)
    {
        return aliasesPorAgregado
            .SelectMany(aliases => aliases.Distinct())
            .CountBy(alias => alias)
            .Any(quantidadeAlias => quantidadeAlias.Value > 1);
    }

    /// <summary>
    /// O agregado que já tem o alias de uma atribuição, ou que o recebe numa atribuição anterior do lote, quando não é o
    /// destino dela; vazio quando nenhum alias está em disputa.
    /// </summary>
    /// <param name="obterDoAlias">A busca do agregado que já tem o alias.</param>
    public static Maybe<TAgregado> ObterOutroAgregadoDoAlias<TAgregado>(
        IEnumerable<AtribuicaoAlias<TAgregado>> atribuicoes,
        Func<Alias, Maybe<TAgregado>> obterDoAlias)
        where TAgregado : class, IAggregateRoot
    {
        Dictionary<Alias, TAgregado> agregadosPorAlias = [];

        foreach ((TAgregado destino, Alias alias) in atribuicoes)
        {
            TAgregado? agregadoAlias = agregadosPorAlias.GetValueOrDefault(alias) ?? obterDoAlias(alias).GetValueOrDefault();
            if (agregadoAlias is not null && !agregadoAlias.Equals(destino))
                return agregadoAlias;

            agregadosPorAlias[alias] = destino;
        }

        return Maybe<TAgregado>.None;
    }
}
