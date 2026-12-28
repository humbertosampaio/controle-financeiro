using Ardalis.SmartEnum;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// A ligação entre a despesa que a fatura trouxe e a recorrente dela, feita depois de a despesa existir. A gerada pela
/// recorrente nasce com ela e não tem ligação.
/// </summary>
public sealed class LigacaoRecorrente : SmartEnum<LigacaoRecorrente>
{
    public static readonly LigacaoRecorrente Vigente = new("Vigente", 0);

    /// <summary>O usuário desfez a ligação, e a geração do mês não a refaz com nenhuma recorrente.</summary>
    public static readonly LigacaoRecorrente Desfeita = new("Desfeita", 1);

    private LigacaoRecorrente(string name, int value) : base(name, value)
    {
    }
}
