using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.PagamentosFatura;

/// <summary>
/// Um cartão cuja fatura do mês de vencimento foi paga. Fica como era ao pagar: corrigir o ciclo do cartão depois não o
/// muda.
/// </summary>
public sealed class CartaoFaturaPaga : ValueObject
{
    public IdCartao IdCartao { get; private set; }

    /// <summary>O mês em que a fatura paga vence.</summary>
    public MesReferencia MesVencimento { get; private set; } = null!;

    private CartaoFaturaPaga()
    {
    }

    private CartaoFaturaPaga(IdCartao idCartao, MesReferencia mesVencimento)
    {
        IdCartao = idCartao;
        MesVencimento = mesVencimento;
    }

    public static CartaoFaturaPaga Criar(IdCartao idCartao, MesReferencia mesVencimento) => new(idCartao, mesVencimento);

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return IdCartao;
        yield return MesVencimento;
    }
}
