namespace ControleFinanceiro.Application.Despesas;

/// <summary>
/// O relato das despesas do cartão criadas quando um texto passou a ser alias de um beneficiário, só com contagens, para
/// o log do tratador.
/// </summary>
/// <param name="ParcelasLigadas">As saídas parceladas que a conciliação ligou às parcelas das despesas novas.</param>
public sealed record DespesasCartaoAliasDto(int DespesasAdiadas, int DespesasParceladas, int ParcelasLigadas)
{
    /// <summary>Nada criado: o beneficiário não existe mais ou não tem mais o alias.</summary>
    public static readonly DespesasCartaoAliasDto Nenhuma = new(DespesasAdiadas: 0, DespesasParceladas: 0, ParcelasLigadas: 0);
}
