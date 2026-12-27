using System.Collections;

namespace ControleFinanceiro.Domain.Shared;

/// <summary>
/// Os pares sem empate entre dois lados, na ordem em que vieram: cada item aceita só o outro do seu par, e por isso aparece
/// num par só. Quem recebe a coleção não precisa conferir de novo, e o empatado fica de fora, porque escolher um dos pares
/// seria palpite.
/// </summary>
public sealed class ParesUnicos<TPrimeiro, TSegundo> : IReadOnlyCollection<(TPrimeiro Primeiro, TSegundo Segundo)>
    where TPrimeiro : notnull
    where TSegundo : notnull
{
    private readonly IReadOnlyList<(TPrimeiro Primeiro, TSegundo Segundo)> _pares;

    public int Count => _pares.Count;

    /// <summary>Separa, entre os pares possíveis, os que não empatam com nenhum outro.</summary>
    /// <param name="paresPossiveis">Todos os pares possíveis entre os dois lados: sem um deles, o empate não aparece.</param>
    public ParesUnicos(IEnumerable<(TPrimeiro Primeiro, TSegundo Segundo)> paresPossiveis)
    {
        (TPrimeiro Primeiro, TSegundo Segundo)[] pares = paresPossiveis.ToArray();
        Dictionary<TPrimeiro, int> quantidadePorPrimeiro = pares.CountBy(par => par.Primeiro).ToDictionary();
        Dictionary<TSegundo, int> quantidadePorSegundo = pares.CountBy(par => par.Segundo).ToDictionary();

        _pares = pares
            .Where(par => quantidadePorPrimeiro[par.Primeiro] == 1)
            .Where(par => quantidadePorSegundo[par.Segundo] == 1)
            .ToArray();
    }

    public IEnumerator<(TPrimeiro Primeiro, TSegundo Segundo)> GetEnumerator() => _pares.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
