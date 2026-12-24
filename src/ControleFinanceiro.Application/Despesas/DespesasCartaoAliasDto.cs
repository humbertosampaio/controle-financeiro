namespace ControleFinanceiro.Application.Despesas;

/// <summary>
/// O relato das despesas do cartão criadas quando um texto passou a ser alias de um beneficiário, só com contagens, para
/// o log do tratador.
/// </summary>
/// <param name="DespesasAdiadas">As das compras à vista do alias.</param>
/// <param name="DespesasParceladas">As das compras parceladas de todos os aliases do beneficiário.</param>
/// <param name="ParcelasLigadas">As saídas parceladas que a conciliação ligou às parcelas.</param>
/// <param name="EstornosLigados">Os estornos ligados às cobranças que eles devolveram, em todas as faturas importadas.</param>
/// <param name="PagamentosFatura">O pagamento repetido das faturas já pagas que trouxeram as compras.</param>
public sealed record DespesasCartaoAliasDto(
    int DespesasAdiadas,
    int DespesasParceladas,
    int ParcelasLigadas,
    int EstornosLigados,
    RepeticaoPagamentoFaturaDto PagamentosFatura)
{
    /// <summary>Nada criado: o beneficiário não existe mais ou não tem mais o alias.</summary>
    public static readonly DespesasCartaoAliasDto Nenhuma = new(
        DespesasAdiadas: 0,
        DespesasParceladas: 0,
        ParcelasLigadas: 0,
        EstornosLigados: 0,
        new RepeticaoPagamentoFaturaDto(DespesasPagas: 0));
}
