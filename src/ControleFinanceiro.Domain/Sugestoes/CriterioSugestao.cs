using Ardalis.SmartEnum;

namespace ControleFinanceiro.Domain.Sugestoes;

/// <summary>O que levou o agente a sugerir a despesa para a transação, ou a vinculá-las sem perguntar.</summary>
public sealed class CriterioSugestao : SmartEnum<CriterioSugestao>
{
    public static readonly CriterioSugestao Beneficiario = new("Beneficiario", 0);
    public static readonly CriterioSugestao AliasExtrato = new("AliasExtrato", 1);
    public static readonly CriterioSugestao Valor = new("Valor", 2);
    public static readonly CriterioSugestao Data = new("Data", 3);

    private CriterioSugestao(string name, int value) : base(name, value)
    {
    }
}
