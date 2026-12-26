using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using System.Collections.Immutable;

namespace ControleFinanceiro.Domain.Sugestoes;

/// <summary>
/// A despesa que o agente sugere para uma transação sem vínculo, com o nível de confiança, os critérios que pesaram e o
/// motivo. Sugerir não vincula: quem decide é o dono, ou o limiar de confiança.
/// </summary>
public sealed class SugestaoVinculo : ValueObject
{
    private const string ErroSemCriterio = "A sugestão precisa de ao menos um critério.";

    public IdTransacao IdTransacao { get; }
    public IdDespesa IdDespesa { get; }
    public NivelConfianca Confianca { get; }
    public IReadOnlySet<CriterioSugestao> Criterios { get; }
    public TextoObrigatorio Motivo { get; }

    private SugestaoVinculo(
        IdTransacao idTransacao,
        IdDespesa idDespesa,
        NivelConfianca confianca,
        IReadOnlySet<CriterioSugestao> criterios,
        TextoObrigatorio motivo)
    {
        IdTransacao = idTransacao;
        IdDespesa = idDespesa;
        Confianca = confianca;
        Criterios = criterios;
        Motivo = motivo;
    }

    /// <summary>A sugestão, ou a falha quando não há critério. Critério repetido conta uma vez.</summary>
    public static Result<SugestaoVinculo> Criar(
        IdTransacao idTransacao,
        IdDespesa idDespesa,
        NivelConfianca confianca,
        IEnumerable<CriterioSugestao> criterios,
        TextoObrigatorio motivo)
    {
        ImmutableHashSet<CriterioSugestao> distintos = criterios.ToImmutableHashSet();
        if (distintos.Count == 0)
            return Result.Failure<SugestaoVinculo>(ErroSemCriterio);

        return new SugestaoVinculo(idTransacao, idDespesa, confianca, distintos, motivo);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return IdTransacao;
        yield return IdDespesa;
        yield return Confianca;
        foreach (CriterioSugestao criterio in Criterios.OrderBy(criterio => criterio.Value))
            yield return criterio;
        yield return Motivo;
    }
}
