using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// Um cartão da conexão. Não traz final: o cartão da fonte pode reunir vários cartões, e cada lançamento da fatura traz
/// o final de quem fez a compra.
/// </summary>
public sealed class CartaoOpenFinance : OrigemOpenFinance
{
    private CartaoOpenFinance(Banco banco, ReferenciaOpenFinance referencia) : base(banco, referencia)
    {
    }

    public static CartaoOpenFinance Criar(Banco banco, ReferenciaOpenFinance referencia) => new(banco, referencia);

    protected override IEnumerable<object?> ComponentesIgualdadeOrigem() => [];
}
