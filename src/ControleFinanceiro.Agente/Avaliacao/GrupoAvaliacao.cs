using Ardalis.SmartEnum;

namespace ControleFinanceiro.Agente.Avaliacao;

/// <summary>Em que grupo do gabarito uma transação listada cai, para a contagem.</summary>
public sealed class GrupoAvaliacao : SmartEnum<GrupoAvaliacao>
{
    /// <summary>O gabarito tem o par, com a despesa no mês: é o grupo da taxa de acerto.</summary>
    public static readonly GrupoAvaliacao ComVinculoNoMes = new("ComVinculoNoMes", 0);

    /// <summary>O gabarito não tem par: a saída segue sem vínculo no mês fechado.</summary>
    public static readonly GrupoAvaliacao SemVinculo = new("SemVinculo", 1);

    /// <summary>O gabarito tem o par, mas a despesa é de outro mês: contado à parte, fora da taxa.</summary>
    public static readonly GrupoAvaliacao ForaDoMes = new("ForaDoMes", 2);

    private GrupoAvaliacao(string name, int value) : base(name, value)
    {
    }
}
