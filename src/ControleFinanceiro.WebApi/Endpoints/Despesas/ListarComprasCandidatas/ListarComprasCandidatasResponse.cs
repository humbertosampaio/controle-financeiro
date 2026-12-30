namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ListarComprasCandidatas;

/// <param name="Meses">Os meses com alguma compra candidata, em ordem.</param>
public sealed record class ListarComprasCandidatasResponse(IReadOnlyList<ListarComprasCandidatasResponse.ComprasMes> Meses)
{
    /// <param name="Compras">As compras candidatas da fatura que vence no mês, por data.</param>
    public sealed record class ComprasMes(int Ano, int Mes, IReadOnlyList<Compra> Compras);

    /// <param name="Descricao">Como a despesa a guarda, sem mascarar documentos.</param>
    /// <param name="Valor">O valor cobrado pela fatura.</param>
    /// <param name="EstaDentroMargem">Verdadeiro quando o valor está dentro da margem da recorrente.</param>
    public sealed record class Compra(Guid IdDespesa, string Descricao, DateOnly Data, decimal Valor, bool EstaDentroMargem);
}
