using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Sugestoes;

/// <summary>
/// A despesa que o agente sugere para uma transação sem vínculo, com o nível de confiança, os critérios que pesaram e o
/// motivo. Sugerir não vincula: quem decide é o dono, ou o limiar de confiança.
/// </summary>
public sealed class SugestaoVinculo : ValueObject
{
    public IdTransacao IdTransacao { get; }
    public IdDespesa IdDespesa { get; }
    public NivelConfianca Confianca { get; }
    public CriteriosSugestao Criterios { get; }
    public TextoObrigatorio Motivo { get; }

    public SugestaoVinculo(
        IdTransacao idTransacao,
        IdDespesa idDespesa,
        NivelConfianca confianca,
        CriteriosSugestao criterios,
        TextoObrigatorio motivo)
    {
        IdTransacao = idTransacao;
        IdDespesa = idDespesa;
        Confianca = confianca;
        Criterios = criterios;
        Motivo = motivo;
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return IdTransacao;
        yield return IdDespesa;
        yield return Confianca;
        yield return Criterios;
        yield return Motivo;
    }
}
