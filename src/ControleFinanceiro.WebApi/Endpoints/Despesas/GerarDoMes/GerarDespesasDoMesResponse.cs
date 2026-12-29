namespace ControleFinanceiro.WebApi.Endpoints.Despesas.GerarDoMes;

/// <summary>As contagens da geração. A recorrente que ainda não é vigente no mês não entra em nenhuma delas.</summary>
/// <param name="Geradas">Quantas despesas a geração criou: uma por recorrente sem despesa no mês cuja fatura, no crédito, ainda não foi importada.</param>
/// <param name="Ligadas">Quantas despesas que a fatura importada já tinha trazido foram ligadas à recorrente delas.</param>
/// <param name="AConfirmar">
/// Quantas recorrentes ficaram sem despesa porque há dúvida sobre a compra: mais de uma serve, uma serve também a outra
/// recorrente ou o valor passa da margem.
/// </param>
/// <param name="SemCompra">
/// Quantas recorrentes ficaram sem despesa porque a fatura importada do mês não traz compra candidata a ser a delas. A de
/// texto ainda sem alias do beneficiário, a estornada e a de ligação desfeita não são candidatas.
/// </param>
/// <param name="JaExistentes">Quantas recorrentes já tinham a despesa do mês e ficaram de fora.</param>
public sealed record class GerarDespesasDoMesResponse(int Geradas, int Ligadas, int AConfirmar, int SemCompra, int JaExistentes);
