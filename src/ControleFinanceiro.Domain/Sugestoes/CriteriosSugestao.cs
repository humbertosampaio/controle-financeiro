namespace ControleFinanceiro.Domain.Sugestoes;

/// <summary>Os critérios que pesaram numa sugestão, ou no vínculo que nasceu dela: ao menos um, sem repetição.</summary>
public sealed class CriteriosSugestao : ValueObject
{
    private const string ErroSemCriterio = "A sugestão precisa de ao menos um critério.";

    /// <summary>Os critérios, em ordem crescente do código.</summary>
    public IReadOnlyList<CriterioSugestao> Itens { get; }

    private CriteriosSugestao(IReadOnlyList<CriterioSugestao> itens)
    {
        Itens = itens;
    }

    /// <summary>Os critérios, ou a falha quando não há nenhum. O repetido conta uma vez.</summary>
    public static Result<CriteriosSugestao> Criar(IEnumerable<CriterioSugestao> criterios)
    {
        CriterioSugestao[] itens = criterios.Distinct().Order().ToArray();
        if (itens.Length == 0)
            return Result.Failure<CriteriosSugestao>(ErroSemCriterio);

        return new CriteriosSugestao(itens.AsReadOnly());
    }

    public static explicit operator CriteriosSugestao(CriterioSugestao[] criterios) => Criar(criterios).Value;

    protected override IEnumerable<object?> GetEqualityComponents() => Itens;
}
