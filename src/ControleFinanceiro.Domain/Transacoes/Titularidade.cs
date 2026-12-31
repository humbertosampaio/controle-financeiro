using Ardalis.SmartEnum;

namespace ControleFinanceiro.Domain.Transacoes;

/// <summary>
/// Se a <see cref="Contraparte"/> de um lançamento é o próprio titular da conta. O titular é o documento inteiro: a matriz e
/// a filial de uma empresa, com CNPJs diferentes, são titulares diferentes.
/// </summary>
public sealed class Titularidade : SmartEnum<Titularidade>
{
    /// <summary>A fonte não diz quem é o titular da contraparte: ela pode ser qualquer um, inclusive o da conta.</summary>
    public static readonly Titularidade NaoInformada = new(nameof(NaoInformada), 0);

    /// <summary>O titular da conta está dos dois lados: o dinheiro foi para outra conta dele, ou veio de uma.</summary>
    public static readonly Titularidade Mesma = new(nameof(Mesma), 1);

    /// <summary>A contraparte tem outro documento: é outra pessoa ou outro CNPJ.</summary>
    public static readonly Titularidade Outra = new(nameof(Outra), 2);

    private Titularidade(string name, int value) : base(name, value)
    {
    }
}
