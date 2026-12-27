using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Sugestoes;

/// <summary>
/// A despesa que o agente sugere para uma transação sem vínculo, com o nível de confiança, os critérios que pesaram e o
/// motivo. Quando outra despesa também pode servir, ela vem como alternativa. Sugerir não vincula: quem decide é o dono,
/// ou o limiar de confiança.
/// </summary>
public sealed class SugestaoVinculo : ValueObject
{
    public const int QuantidadeMaximaAlternativas = 2;

    private const string ErroAlternativaRepetida = "A alternativa repete outra despesa da sugestão.";

    public IdTransacao IdTransacao { get; }
    public IdDespesa IdDespesa { get; }
    public NivelConfianca Confianca { get; }
    public CriteriosSugestao Criterios { get; }
    public TextoObrigatorio Motivo { get; }

    /// <summary>As outras despesas que também podem servir, na ordem em que foram indicadas.</summary>
    public IReadOnlyList<IdDespesa> Alternativas { get; }

    public bool PossuiAlternativas => Alternativas.Count > 0;

    private SugestaoVinculo(
        IdTransacao idTransacao,
        IdDespesa idDespesa,
        NivelConfianca confianca,
        CriteriosSugestao criterios,
        TextoObrigatorio motivo,
        IReadOnlyList<IdDespesa> alternativas)
    {
        IdTransacao = idTransacao;
        IdDespesa = idDespesa;
        Confianca = confianca;
        Criterios = criterios;
        Motivo = motivo;
        Alternativas = alternativas;
    }

    /// <summary>
    /// A sugestão, ou a falha quando há mais de <see cref="QuantidadeMaximaAlternativas"/> alternativas ou quando uma delas
    /// repete outra ou a despesa sugerida.
    /// </summary>
    public static Result<SugestaoVinculo> Criar(
        IdTransacao idTransacao,
        IdDespesa idDespesa,
        NivelConfianca confianca,
        CriteriosSugestao criterios,
        TextoObrigatorio motivo,
        IEnumerable<IdDespesa> alternativas)
    {
        IdDespesa[] despesasAlternativas = alternativas.ToArray();
        if (despesasAlternativas.Length > QuantidadeMaximaAlternativas)
            return Result.Failure<SugestaoVinculo>($"A sugestão aceita até {QuantidadeMaximaAlternativas} alternativas.");

        IdDespesa[] despesas = [idDespesa, .. despesasAlternativas];
        if (despesas.Distinct().Count() < despesas.Length)
            return Result.Failure<SugestaoVinculo>(ErroAlternativaRepetida);

        return new SugestaoVinculo(idTransacao, idDespesa, confianca, criterios, motivo, despesasAlternativas.AsReadOnly());
    }

    /// <summary>
    /// Verdadeiro quando a sugestão pode virar vínculo sem perguntar ao usuário: a confiança dela é o
    /// <paramref name="limiar"/> ou um nível acima dele, e não há alternativa, que a torna ambígua.
    /// </summary>
    public bool PermiteVinculoAutomatico(NivelConfianca limiar) => !PossuiAlternativas && Confianca.Atinge(limiar);

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return IdTransacao;
        yield return IdDespesa;
        yield return Confianca;
        yield return Criterios;
        yield return Motivo;
        foreach (IdDespesa alternativa in Alternativas)
            yield return alternativa;
    }
}
