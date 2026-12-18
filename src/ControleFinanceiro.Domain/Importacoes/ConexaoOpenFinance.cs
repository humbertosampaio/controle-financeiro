using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// Uma conexão que o usuário autorizou no Open Finance, num banco: a situação dela, o vencimento do consentimento e as
/// contas e os cartões que ela dá a ler.
/// </summary>
public sealed class ConexaoOpenFinance : ValueObject
{
    public Banco Banco { get; }
    public SituacaoConexaoOpenFinance Situacao { get; }

    /// <summary>O dia em que o consentimento vence; vazio quando a fonte não informa.</summary>
    public DateOnly? ConsentimentoVenceEm { get; }

    /// <summary>As contas e os cartões, na ordem da fonte.</summary>
    public IReadOnlyList<OrigemOpenFinance> Origens { get; }

    private ConexaoOpenFinance(
        Banco banco,
        SituacaoConexaoOpenFinance situacao,
        DateOnly? consentimentoVenceEm,
        IEnumerable<OrigemOpenFinance> origens)
    {
        Banco = banco;
        Situacao = situacao;
        ConsentimentoVenceEm = consentimentoVenceEm;
        Origens = origens.ToList().AsReadOnly();
    }

    /// <exception cref="ArgumentException">Quando uma origem é de outro banco.</exception>
    public static ConexaoOpenFinance Criar(
        Banco banco,
        SituacaoConexaoOpenFinance situacao,
        DateOnly? consentimentoVenceEm,
        IEnumerable<OrigemOpenFinance> origens)
    {
        List<OrigemOpenFinance> lista = origens.ToList();

        if (lista.Any(origem => origem.Banco != banco))
            throw new ArgumentException("Toda origem da conexão é do banco dela.", nameof(origens));

        return new ConexaoOpenFinance(banco, situacao, consentimentoVenceEm, lista);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Banco;
        yield return Situacao;
        yield return ConsentimentoVenceEm;

        foreach (OrigemOpenFinance origem in Origens)
            yield return origem;
    }
}
