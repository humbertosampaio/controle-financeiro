using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Importacoes;

[ValueObject]
public readonly partial struct IdImportacao
{
    private static Validation Validate(Guid input) => Id.Validar(input);
}

/// <summary>
/// O registro de uma importação: de qual fonte, que período cobria e quantos lançamentos trazia. O extrato de uma
/// conta é a <see cref="ImportacaoExtrato"/>, e a fatura de um cartão, com o vencimento, a <see cref="ImportacaoFatura"/>.
/// </summary>
/// <remarks>
/// Cada transação guarda o <see cref="IdImportacao"/> da importação que a criou. Quantas eram novas não fica
/// aqui: são as transações ligadas a ela.
/// </remarks>
public abstract class Importacao : AggregateRoot<IdImportacao>, IPertenceAoUsuario
{
    public IdUsuario IdUsuario { get; private set; }
    public FonteImportacao Fonte { get; private set; } = null!;
    public Periodo Periodo { get; private set; } = null!;
    public int Lidas { get; private set; }
    public DateTimeOffset ImportadaEm { get; private set; }

    /// <summary>Verdadeiro quando a importação veio do Open Finance, e não de um arquivo.</summary>
    public bool EhOpenFinance => FonteImportacao.OpenFinance.Contains(Fonte);

    protected Importacao()
    {
    }

    /// <param name="lidas">Quantos lançamentos o arquivo trazia.</param>
    protected Importacao(
        IdImportacao id,
        IdUsuario idUsuario,
        FonteImportacao fonte,
        Periodo periodo,
        int lidas,
        DateTimeOffset importadaEm)
            : base(id)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(lidas);

        IdUsuario = idUsuario;
        Fonte = fonte;
        Periodo = periodo;
        Lidas = lidas;
        ImportadaEm = importadaEm;
    }
}
