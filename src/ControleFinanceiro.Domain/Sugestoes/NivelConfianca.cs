using Ardalis.SmartEnum;

namespace ControleFinanceiro.Domain.Sugestoes;

/// <summary>O quanto o agente confia na sugestão. A ordem do valor serve ao limiar de quem decide vincular sozinho.</summary>
public sealed class NivelConfianca : SmartEnum<NivelConfianca>
{
    public static readonly NivelConfianca Baixa = new("Baixa", 0);
    public static readonly NivelConfianca Media = new("Media", 1);
    public static readonly NivelConfianca Alta = new("Alta", 2);

    private NivelConfianca(string name, int value) : base(name, value)
    {
    }
}
