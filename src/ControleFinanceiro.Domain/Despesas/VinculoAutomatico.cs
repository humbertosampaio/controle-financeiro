using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using System.Collections.Immutable;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// O registro de que o agente vinculou a transação à despesa que o guarda sem perguntar ao usuário, com a confiança, os
/// critérios que pesaram e o momento.
/// </summary>
public sealed class VinculoAutomatico : ValueObject
{
    private const string ErroSemCriterio = "O vínculo automático precisa de ao menos um critério.";
    private const string ErroConfiancaInsuficiente = "A confiança não basta para um vínculo automático.";

    public IdTransacao IdTransacao { get; }
    public NivelConfianca Confianca { get; }
    public IReadOnlySet<CriterioSugestao> Criterios { get; }
    public DateTimeOffset RegistradoEm { get; }

    private VinculoAutomatico(
        IdTransacao idTransacao,
        NivelConfianca confianca,
        IReadOnlySet<CriterioSugestao> criterios,
        DateTimeOffset registradoEm)
    {
        IdTransacao = idTransacao;
        Confianca = confianca;
        Criterios = criterios;
        RegistradoEm = registradoEm;
    }

    /// <summary>
    /// O registro, ou a falha quando não há critério ou quando a confiança não
    /// <see cref="NivelConfianca.PermiteVinculoAutomatico"/>. Critério repetido conta uma vez.
    /// </summary>
    public static Result<VinculoAutomatico> Criar(
        IdTransacao idTransacao,
        NivelConfianca confianca,
        IEnumerable<CriterioSugestao> criterios,
        DateTimeOffset registradoEm)
    {
        if (!confianca.PermiteVinculoAutomatico)
            return Result.Failure<VinculoAutomatico>(ErroConfiancaInsuficiente);

        ImmutableHashSet<CriterioSugestao> distintos = criterios.ToImmutableHashSet();
        if (distintos.Count == 0)
            return Result.Failure<VinculoAutomatico>(ErroSemCriterio);

        return new VinculoAutomatico(idTransacao, confianca, distintos, registradoEm);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return IdTransacao;
        yield return Confianca;
        foreach (CriterioSugestao criterio in Criterios.Order())
            yield return criterio;
        yield return RegistradoEm;
    }
}
