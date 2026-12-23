namespace ControleFinanceiro.Domain.Transacoes;

/// <summary>
/// Uma compra do cartão que gera despesa parcelada (<see cref="ICompraCartao.GeraDespesaParcelada"/>), com a parcela sempre
/// presente.
/// </summary>
internal sealed class CompraParceladaCartao
{
    public ICompraCartao Compra { get; }
    public Parcela Parcela { get; }

    /// <remarks>Só o <see cref="ICompraCartao.ComoParcelada"/> confere que a compra gera despesa parcelada.</remarks>
    internal CompraParceladaCartao(ICompraCartao compra, Parcela parcela)
    {
        Compra = compra;
        Parcela = parcela;
    }
}
