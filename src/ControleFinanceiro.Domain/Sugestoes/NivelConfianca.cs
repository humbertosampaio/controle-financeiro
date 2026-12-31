using Ardalis.SmartEnum;

namespace ControleFinanceiro.Domain.Sugestoes;

/// <summary>
/// O quanto o agente confia na sugestão, ou no vínculo que fez a partir dela. A ordem do valor serve ao limiar de quem
/// decide vincular sozinho.
/// </summary>
public sealed class NivelConfianca : SmartEnum<NivelConfianca>
{
    public static readonly NivelConfianca Baixa = new("Baixa", 0);
    public static readonly NivelConfianca Media = new("Média", 1);
    public static readonly NivelConfianca Alta = new("Alta", 2);

    /// <summary>Os níveis que servem de limiar do vínculo automático, em ordem.</summary>
    /// <remarks>
    /// Calculado a cada leitura: um valor estático leria o <c>List</c> durante a inicialização do tipo, que falha quando é o
    /// próprio SmartEnum que a dispara, como num <c>FromName</c>.
    /// </remarks>
    public static IReadOnlyList<NivelConfianca> LimiaresVinculoAutomatico =>
        List.Where(nivel => nivel.PermiteVinculoAutomatico).Order().ToArray();

    /// <summary>Verdadeiro quando o nível basta para um vínculo sem confirmação do usuário: a média e a alta, nunca a baixa.</summary>
    public bool PermiteVinculoAutomatico => Atinge(Media);

    private NivelConfianca(string name, int value) : base(name, value)
    {
    }

    /// <summary>Verdadeiro quando o nível é o <paramref name="limiar"/> ou um acima dele.</summary>
    public bool Atinge(NivelConfianca limiar) => this >= limiar;
}
