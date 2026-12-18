using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Infrastructure.Pluggy;

/// <summary>
/// O banco de cada conector da Pluggy. O item do MeuPluggy traz o conector do banco de origem, e não o do MeuPluggy:
/// é por ele que a fonte sabe o banco de uma conexão.
/// </summary>
internal static class ConectoresPluggy
{
    public const long C6 = 626;
    public const long MercadoPago = 606;

    private static readonly Dictionary<long, Banco> _bancos = new()
    {
        [C6] = Banco.C6,
        [MercadoPago] = Banco.MercadoPago,
    };

    /// <summary>Vazio quando o conector é de um banco que o app ainda não conhece.</summary>
    public static Maybe<Banco> ObterBanco(long idConector) => _bancos.GetValueOrDefault(idConector);
}
