using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// O registro de que o agente vinculou a transação à despesa que o guarda sem perguntar ao usuário, com a confiança, os
/// critérios que pesaram e o momento.
/// </summary>
public sealed class VinculoAutomatico : ValueObject
{
    private const string ErroConfiancaInsuficiente = "A confiança não basta para um vínculo automático.";

    public IdTransacao IdTransacao { get; }
    public NivelConfianca Confianca { get; }
    public CriteriosSugestao Criterios { get; }
    public DateTimeOffset RegistradoEm { get; }

    private VinculoAutomatico(
        IdTransacao idTransacao,
        NivelConfianca confianca,
        CriteriosSugestao criterios,
        DateTimeOffset registradoEm)
    {
        IdTransacao = idTransacao;
        Confianca = confianca;
        Criterios = criterios;
        RegistradoEm = registradoEm;
    }

    /// <summary>O registro, ou a falha quando a confiança não <see cref="NivelConfianca.PermiteVinculoAutomatico"/>.</summary>
    public static Result<VinculoAutomatico> Criar(
        IdTransacao idTransacao,
        NivelConfianca confianca,
        CriteriosSugestao criterios,
        DateTimeOffset registradoEm)
    {
        if (!confianca.PermiteVinculoAutomatico)
            return Result.Failure<VinculoAutomatico>(ErroConfiancaInsuficiente);

        return new VinculoAutomatico(idTransacao, confianca, criterios, registradoEm);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return IdTransacao;
        yield return Confianca;
        yield return Criterios;
        yield return RegistradoEm;
    }
}
