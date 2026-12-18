using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// O que reconhece a mesma compra parcelada entre faturas: cartão, data, beneficiário e total de parcelas. O texto fica de
/// fora porque o banco o muda entre faturas, e os aliases ligam cada variação ao beneficiário; o valor, porque parcelas da
/// mesma compra podem ter valores diferentes. Compras gêmeas, do mesmo beneficiário no mesmo dia e com o mesmo total, têm
/// a mesma chave.
/// </summary>
public sealed class ChaveCompraParcelada : ValueObject
{
    public IdCartao IdCartao { get; }
    public DateOnly Data { get; }
    public IdBeneficiario IdBeneficiario { get; }
    public int TotalParcelas { get; }

    public ChaveCompraParcelada(IdCartao idCartao, DateOnly data, IdBeneficiario idBeneficiario, int totalParcelas)
    {
        IdCartao = idCartao;
        Data = data;
        IdBeneficiario = idBeneficiario;
        TotalParcelas = totalParcelas;
    }

    /// <param name="transacao">Uma transação parcelada, o que quem chama já conferiu.</param>
    /// <param name="idBeneficiario">O beneficiário a quem o texto da transação foi atribuído.</param>
    internal static ChaveCompraParcelada DaTransacao(TransacaoCartao transacao, IdBeneficiario idBeneficiario) =>
        DaCompra(transacao.IdCartao, transacao, idBeneficiario);

    /// <param name="compra">Uma compra parcelada do cartão, o que quem chama já conferiu.</param>
    /// <param name="idBeneficiario">O beneficiário a quem o texto da compra foi atribuído.</param>
    internal static ChaveCompraParcelada DaCompra(IdCartao idCartao, ICompraCartao compra, IdBeneficiario idBeneficiario) =>
        new(idCartao, compra.Data, idBeneficiario, compra.Parcela!.Total);

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return IdCartao;
        yield return Data;
        yield return IdBeneficiario;
        yield return TotalParcelas;
    }
}
